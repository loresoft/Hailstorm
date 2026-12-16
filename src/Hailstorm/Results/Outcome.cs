namespace Hailstorm.Results;

/// <summary>
/// The outcome of a step or an iteration.
/// </summary>
public enum Outcome
{
    /// <summary>Completed without an error.</summary>
    Passed,

    /// <summary>Stopped by an exception.</summary>
    Failed,

    /// <summary>Ended early by a step, or because the test run was stopped.</summary>
    Canceled,
}
