using Hailstorm.Reporting;

namespace Hailstorm;

/// <summary>
/// The resolved settings for one run of a scenario.
/// </summary>
public sealed class ScenarioRun
{
    /// <summary>
    /// The scenario name, which is also the service key of its steps.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The total number of iterations to run, shared by all concurrent workers.
    /// </summary>
    public required int Iterations { get; init; }

    /// <summary>
    /// The number of iterations to run at the same time.
    /// </summary>
    public required int Concurrency { get; init; }

    /// <summary>
    /// The minimum time to wait between steps, in milliseconds.
    /// </summary>
    public int StepDelay { get; init; }

    /// <summary>
    /// The most random time to add to each <see cref="StepDelay"/>, in milliseconds.
    /// </summary>
    public int StepJitter { get; init; }

    /// <summary>
    /// The names of the steps to run; when empty, all registered steps run.
    /// </summary>
    public IReadOnlyList<string> Sequence { get; init; } = [];

    /// <summary>
    /// The global parameters merged with the parameters of the scenario.
    /// </summary>
    public required ScenarioParameters Parameters { get; init; }

    /// <summary>
    /// The services of the host. Create a scope for each iteration.
    /// </summary>
    public required IServiceProvider Services { get; init; }

    /// <summary>
    /// Shows the progress. Call <see cref="IProgressReporter.IterationCompleted"/> after each iteration.
    /// </summary>
    public required IProgressReporter Reporter { get; init; }

    /// <summary>
    /// Gets the time to wait before the next step: the delay and a random part of the jitter.
    /// </summary>
    /// <returns>A time from <see cref="StepDelay"/> to <see cref="StepDelay"/> plus <see cref="StepJitter"/>.</returns>
    internal TimeSpan NextDelay()
        => TimeSpan.FromMilliseconds((double)StepDelay + Random.Shared.NextInt64((long)StepJitter + 1));
}
