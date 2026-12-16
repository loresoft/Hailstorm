namespace Hailstorm.Results;

/// <summary>
/// The result of one step in an iteration.
/// </summary>
public sealed class StepResult
{
    /// <summary>
    /// The name of the step.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The outcome of the step.
    /// </summary>
    public required Outcome Outcome { get; init; }

    /// <summary>
    /// The time that the step took.
    /// </summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>
    /// The error message or cancel reason, or <see langword="null"/> when the step passed or no reason was specified.
    /// </summary>
    public string? Message { get; init; }
}
