namespace Hailstorm.Results;

/// <summary>
/// An error message or cancel reason, and how often it occurred in a step.
/// </summary>
/// <param name="Step">The name of the step.</param>
/// <param name="Outcome">The outcome of the step: failed or canceled.</param>
/// <param name="Message">The error message or cancel reason. Empty when no reason was specified.</param>
/// <param name="Count">The number of times that the message occurred.</param>
public sealed record ResultMessage(
    string Step,
    Outcome Outcome,
    string Message,
    int Count
);
