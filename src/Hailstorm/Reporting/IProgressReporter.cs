namespace Hailstorm.Reporting;

/// <summary>
/// Shows the progress of a test run. Members can be called from concurrent iterations.
/// </summary>
public interface IProgressReporter
{
    /// <summary>
    /// Called by the runner when a scenario starts.
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    /// <param name="iterations">The total number of iterations to run.</param>
    void ScenarioStarted(string scenario, int iterations);

    /// <summary>
    /// Called by the scenario when an iteration ends, whatever its outcome.
    /// </summary>
    void IterationCompleted();

    /// <summary>
    /// Writes a line of text to the console.
    /// </summary>
    /// <param name="message">The text to write.</param>
    void WriteLine(string message);
}
