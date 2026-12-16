using System.Diagnostics;

using Hailstorm.Results;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hailstorm;

/// <summary>
/// Runs the <see cref="ISequenceStep{TState}"/> services that have the same service key as the scenario.
/// </summary>
/// <typeparam name="TState">The type of the state shared by the steps of an iteration.</typeparam>
public partial class Scenario<TState> : IScenario
    where TState : class, new()
{
    /// <summary>
    /// Creates the state for an iteration.
    /// </summary>
    /// <remarks>
    /// An exception thrown here ends the test run without a report. It is not reported as a failed iteration.
    /// </remarks>
    /// <param name="parameters">The parameters of the scenario.</param>
    /// <returns>A new state. Do not share an instance between iterations, because they can run at the same time.</returns>
    protected virtual TState CreateState(ScenarioParameters parameters) => new();

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The scenario has no steps, or its sequence contains an unknown step.</exception>
    public async Task<ScenarioResult> RunAsync(ScenarioRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);

        // resolve the steps before starting, so that a registration or sequence error stops the run
        IReadOnlyList<string> stepNames;
        await using (var scope = run.Services.CreateAsyncScope())
            stepNames = [.. ResolveSteps(run, scope.ServiceProvider).Select(step => step.Name)];

        var logger = run.Services.GetRequiredService<ILoggerFactory>().CreateLogger($"{nameof(Hailstorm)}.{run.Name}");
        var lastIteration = 0;

        // also stops the other workers when one throws, because the run then ends without a report
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var requests = new RequestCounter();

        var timestamp = Stopwatch.GetTimestamp();

        var workers = Enumerable
            .Range(0, Math.Min(run.Concurrency, run.Iterations))
            .Select(_ => Task.Run(RunWorkerAsync, CancellationToken.None));

        var iterations = await Task.WhenAll(workers);

        return new ScenarioResult
        {
            Name = run.Name,
            RequestedIterations = run.Iterations,
            Concurrency = run.Concurrency,
            StepDelay = run.StepDelay,
            StepJitter = run.StepJitter,
            Duration = Stopwatch.GetElapsedTime(timestamp),
            Requests = requests.Count,
            Sequence = stepNames,
            Iterations = [.. iterations.SelectMany(results => results).OrderBy(result => result.Iteration)],
        };

        // each worker takes the next iteration until none are left
        async Task<List<IterationResult>> RunWorkerAsync()
        {
            var results = new List<IterationResult>();

            try
            {
                while (!stopping.IsCancellationRequested)
                {
                    var iteration = Interlocked.Increment(ref lastIteration);
                    if (iteration > run.Iterations)
                        break;

                    var result = await RunIterationAsync(run, iteration, logger, stopping.Token);

                    results.Add(result);

                    run.Reporter.IterationCompleted();
                }
            }
            catch
            {
                await stopping.CancelAsync();
                throw;
            }

            return results;
        }
    }

    private async Task<IterationResult> RunIterationAsync(
        ScenarioRun run,
        int iteration,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        await using var scope = run.Services.CreateAsyncScope();

        var steps = ResolveSteps(run, scope.ServiceProvider);

        var context = new ScenarioContext<TState>
        {
            Scenario = run.Name,
            Iteration = iteration,
            State = CreateState(run.Parameters),
            Parameters = run.Parameters,
            Services = scope.ServiceProvider,
            Logger = logger,
            Reporter = run.Reporter,
            CancellationToken = cancellationToken,
        };

        var results = new List<StepResult>(steps.Count);

        foreach (var step in steps)
        {
            if (results.Count > 0)
                await WaitAsync(run, cancellationToken);

            context.Step = step.Name;

            var result = await RunStepAsync(step, context);

            results.Add(result);

            // later steps depend on this one, so stop at the first step that does not pass
            if (result.Outcome != Outcome.Passed)
                break;
        }

        return new IterationResult
        {
            Iteration = iteration,
            Outcome = results[^1].Outcome,
            Duration = results.Aggregate(TimeSpan.Zero, (total, result) => total + result.Duration),
            Steps = results,
        };
    }

    private static async Task WaitAsync(ScenarioRun run, CancellationToken cancellationToken)
    {
        var delay = run.NextDelay();
        if (delay == TimeSpan.Zero)
            return;

        // when the run is stopped, the next step reports it
        await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    private static async Task<StepResult> RunStepAsync(ISequenceStep<TState> step, ScenarioContext<TState> context)
    {
        var timestamp = Stopwatch.GetTimestamp();

        try
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            await step.ExecuteAsync(context);

            return context.IsCanceled
                ? CreateResult(Outcome.Canceled, context.CancelReason)
                : CreateResult(Outcome.Passed);
        }
        catch (Exception ex) when (context.CancellationToken.IsCancellationRequested)
        {
            // any exception, because some clients throw their own type when a request is canceled, such as gRPC
            return CreateResult(Outcome.Canceled, "The test run was stopped.", ex is OperationCanceledException ? null : ex);
        }
        catch (Exception ex)
        {
            // includes a request timeout, which is an OperationCanceledException without the run being stopped
            return CreateResult(Outcome.Failed, ex.Message, ex);
        }

        StepResult CreateResult(Outcome outcome, string? message = null, Exception? exception = null)
        {
            var duration = Stopwatch.GetElapsedTime(timestamp);

            // failures are in the report; debug level keeps a load test from flooding the console
            LogStepCompleted(context.Logger, exception, context.Iteration, context.Step, outcome, duration.TotalMilliseconds);

            return new StepResult
            {
                Name = context.Step,
                Outcome = outcome,
                Duration = duration,
                Message = message,
            };
        }
    }

    private static List<ISequenceStep<TState>> ResolveSteps(ScenarioRun run, IServiceProvider services)
    {
        var registered = services.GetKeyedServices<ISequenceStep<TState>>(run.Name).ToList();

        if (registered.Count == 0)
            throw new InvalidOperationException($"Scenario '{run.Name}' has no steps. Register {nameof(ISequenceStep<>)}<{typeof(TState).Name}> services with the key '{run.Name}'.");

        // steps with the same order stay in registration order, because the sort is stable
        if (run.Sequence.Count == 0)
            return [.. registered.OrderBy(step => step.Order)];

        return [.. run.Sequence.Select(name =>
            registered.Find(step => string.Equals(step.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Scenario '{run.Name}' has no step named '{name}'. Available steps: {string.Join(", ", registered.Select(step => step.Name).Distinct())}"))];
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Iteration {Iteration}, {Step}: {Outcome} in {Milliseconds:F1} ms")]
    private static partial void LogStepCompleted(ILogger logger, Exception? exception, int iteration, string step, Outcome outcome, double milliseconds);
}
