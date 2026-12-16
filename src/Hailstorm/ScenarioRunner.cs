using System.Diagnostics;

using Hailstorm.Reporting;
using Hailstorm.Results;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hailstorm;

/// <summary>
/// Runs registered scenarios with the configured settings.
/// </summary>
/// <param name="services">The services of the host.</param>
/// <param name="registry">The registered scenarios.</param>
/// <param name="options">The settings for the test run.</param>
public sealed class ScenarioRunner(
    IServiceProvider services,
    ScenarioRegistry registry,
    IOptions<HailstormOptions> options)
{
    /// <summary>
    /// Runs the named scenarios, or all scenarios when no names are specified.
    /// When canceled, the report contains the iterations that were completed.
    /// </summary>
    /// <param name="names">The names of the scenarios to run, in order.</param>
    /// <param name="reporter">Shows the progress of the run.</param>
    /// <param name="cancellationToken">Stops the test run when canceled.</param>
    /// <returns>The report of the test run.</returns>
    /// <exception cref="InvalidOperationException">A scenario, step, or node is not found, or a setting is not valid.</exception>
    public async Task<RunReport> RunAsync(
        IReadOnlyCollection<string>? names,
        IProgressReporter reporter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reporter);

        var settings = options.Value;
        var address = settings.GetAddress();

        // create every run first, so that a settings error is found before any scenario starts
        var runs = registry.Find(names).Select(name => CreateRun(name, settings, reporter)).ToList();

        var results = new List<ScenarioResult>(runs.Count);
        var started = DateTimeOffset.Now;
        var timestamp = Stopwatch.GetTimestamp();

        // one scenario at a time, so that scenarios do not affect each other's timings
        foreach (var run in runs)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            reporter.ScenarioStarted(run.Name, run.Iterations);

            var scenario = services.GetRequiredKeyedService<IScenario>(run.Name);
            results.Add(await scenario.RunAsync(run, cancellationToken));
        }

        return new RunReport
        {
            Environment = settings.Environment,
            Address = address,
            Started = started,
            Duration = Stopwatch.GetElapsedTime(timestamp),
            IsStopped = cancellationToken.IsCancellationRequested,
            Scenarios = results,
        };
    }

    private ScenarioRun CreateRun(string name, HailstormOptions settings, IProgressReporter reporter)
    {
        var scenario = settings.Scenarios.GetValueOrDefault(name) ?? new ScenarioOptions();

        if (scenario.Iterations < 1)
            throw new InvalidOperationException($"Scenario '{name}' must have at least 1 iteration.");

        if (scenario.Concurrency < 1)
            throw new InvalidOperationException($"Scenario '{name}' must have a concurrency of at least 1.");

        if (scenario.StepDelay < 0 || scenario.StepJitter < 0)
            throw new InvalidOperationException($"Scenario '{name}' must not have a negative step delay or jitter.");

        return new ScenarioRun
        {
            Name = name,
            Iterations = scenario.Iterations,
            Concurrency = scenario.Concurrency,
            StepDelay = scenario.StepDelay,
            StepJitter = scenario.StepJitter,
            Sequence = scenario.Sequence,
            Parameters = new ScenarioParameters(settings.Parameters, scenario.Parameters),
            Services = services,
            Reporter = reporter,
        };
    }
}
