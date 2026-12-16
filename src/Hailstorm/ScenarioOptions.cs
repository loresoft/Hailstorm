namespace Hailstorm;

/// <summary>
/// Settings for one scenario.
/// </summary>
public class ScenarioOptions
{
    /// <summary>
    /// The total number of times to run the sequence, shared by all concurrent workers. The default is 1.
    /// </summary>
    public int Iterations { get; set; } = 1;

    /// <summary>
    /// The number of iterations to run at the same time. The default is 1.
    /// </summary>
    public int Concurrency { get; set; } = 1;

    /// <summary>
    /// The minimum time to wait between the steps of an iteration, in milliseconds. The default is 0.
    /// </summary>
    public int StepDelay { get; set; }

    /// <summary>
    /// The most random time to add to each <see cref="StepDelay"/>, in milliseconds, so that concurrent iterations do not stay in step. The default is 0.
    /// </summary>
    public int StepJitter { get; set; }

    /// <summary>
    /// The names of the steps to run, in order. When empty, all registered steps run by <see cref="ISequenceStep{TState}.Order"/>, then in registration order.
    /// </summary>
    public List<string> Sequence { get; set; } = [];

    /// <summary>
    /// Parameters for this scenario. These override the parameters in <see cref="HailstormOptions.Parameters"/>.
    /// </summary>
    public Dictionary<string, string?> Parameters { get; set; } = [with(StringComparer.OrdinalIgnoreCase)];
}
