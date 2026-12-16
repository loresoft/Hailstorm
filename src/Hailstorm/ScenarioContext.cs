using Hailstorm.Reporting;

using Microsoft.Extensions.Logging;

namespace Hailstorm;

/// <summary>
/// The context passed to each step of an iteration. Every iteration has its own context.
/// </summary>
/// <typeparam name="TState">The type of the state shared by the steps of an iteration.</typeparam>
public sealed class ScenarioContext<TState>
    where TState : class
{
    /// <summary>
    /// The name of the running scenario.
    /// </summary>
    public required string Scenario { get; init; }

    /// <summary>
    /// The iteration number, starting at 1.
    /// </summary>
    public required int Iteration { get; init; }

    /// <summary>
    /// The name of the running step.
    /// </summary>
    public string Step { get; internal set; } = string.Empty;

    /// <summary>
    /// The state shared by the steps of this iteration.
    /// </summary>
    public required TState State { get; init; }

    /// <summary>
    /// The parameters from configuration and the command line.
    /// </summary>
    public required ScenarioParameters Parameters { get; init; }

    /// <summary>
    /// The services scoped to this iteration.
    /// </summary>
    public required IServiceProvider Services { get; init; }

    /// <summary>
    /// The logger for the scenario. Logs at the debug level or above are shown with the <c>--verbose</c> option.
    /// </summary>
    public required ILogger Logger { get; init; }

    /// <summary>
    /// Writes to the console while the progress bar is displayed.
    /// </summary>
    public required IProgressReporter Reporter { get; init; }

    /// <summary>
    /// Canceled when the test run is stopped.
    /// </summary>
    public required CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Indicates whether a step called <see cref="Cancel"/>.
    /// </summary>
    public bool IsCanceled { get; private set; }

    /// <summary>
    /// The reason passed to <see cref="Cancel"/>, if any.
    /// </summary>
    public string? CancelReason { get; private set; }

    /// <summary>
    /// Skips the remaining steps of this iteration without failing it. Other iterations are not affected.
    /// </summary>
    /// <param name="reason">The reason to show in the report.</param>
    public void Cancel(string? reason = null)
    {
        IsCanceled = true;
        CancelReason = reason;
    }
}
