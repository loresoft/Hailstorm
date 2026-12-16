namespace Hailstorm.Results;

/// <summary>
/// The result of one iteration of a scenario.
/// </summary>
public sealed class IterationResult
{
    /// <summary>
    /// The iteration number, starting at 1.
    /// </summary>
    public required int Iteration { get; init; }

    /// <summary>
    /// The outcome of the last step that ran.
    /// </summary>
    public required Outcome Outcome { get; init; }

    /// <summary>
    /// The total time of the steps, without the waits between them.
    /// </summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>
    /// The results of the steps that ran, in sequence order. Skipped steps are not included.
    /// </summary>
    public required IReadOnlyList<StepResult> Steps { get; init; }
}
