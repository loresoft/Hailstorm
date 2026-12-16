using Hailstorm.Results;

namespace Hailstorm;

/// <summary>
/// A test scenario. Register it as a keyed service; the service key is the scenario name.
/// </summary>
/// <remarks>
/// Derive from <see cref="Scenario{TState}"/> to run the <see cref="ISequenceStep{TState}"/> services registered with the same key.
/// </remarks>
public interface IScenario
{
    /// <summary>
    /// Runs all iterations of the scenario.
    /// </summary>
    /// <param name="run">The settings and services for this run.</param>
    /// <param name="cancellationToken">Stops the test run when canceled.</param>
    /// <returns>The results of the iterations that ran.</returns>
    Task<ScenarioResult> RunAsync(ScenarioRun run, CancellationToken cancellationToken);
}
