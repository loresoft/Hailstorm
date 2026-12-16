namespace Hailstorm.Results;

/// <summary>
/// The result of a test run.
/// </summary>
public sealed class RunReport
{
    /// <summary>
    /// The name of the environment that was tested.
    /// </summary>
    public string? Environment { get; init; }

    /// <summary>
    /// The address of the host or node that was tested. A user name and password are removed, because reports are shared.
    /// </summary>
    public Uri? Address
    {
        get;
        init => field = CleanUri(value);
    }

    /// <summary>
    /// The local time at which the run started.
    /// </summary>
    public required DateTimeOffset Started { get; init; }

    /// <summary>
    /// The total time of the run.
    /// </summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>
    /// Indicates that the run was stopped before all iterations were completed.
    /// </summary>
    public bool IsStopped { get; init; }

    /// <summary>
    /// The results of the scenarios in the order they ran. Scenarios that did not start are not included.
    /// </summary>
    public required IReadOnlyList<ScenarioResult> Scenarios { get; init; }

    /// <summary>
    /// The outcome of the whole run. Iterations ended early by a step do not fail the run.
    /// </summary>
    public Outcome Outcome
    {
        get
        {
            if (Scenarios.Any(scenario => scenario.HasFailures))
                return Outcome.Failed;

            return IsStopped ? Outcome.Canceled : Outcome.Passed;
        }
    }


    private static Uri? CleanUri(Uri? value)
    {
        if (value is { IsAbsoluteUri: true, UserInfo.Length: > 0 })
            return new UriBuilder(value) { UserName = string.Empty, Password = string.Empty }.Uri;

        return value;
    }

}
