using System.Globalization;

using Hailstorm.Results;

namespace Hailstorm.Reporting;

/// <summary>
/// The table content shared by the report outputs.
/// </summary>
internal static class ReportTable
{
    /// <summary>
    /// The most messages to list for a scenario, because messages with unique values could otherwise fill the report.
    /// </summary>
    public const int MaxMessages = 10;

    /// <summary>
    /// All columns. The first column is text, the others are numbers.
    /// </summary>
    public static readonly ReportColumn[] Columns =
    [
        new("Step", summary => summary.Name),
        new("Pass", summary => summary.Passed.ToString(CultureInfo.InvariantCulture)),
        new("Fail", summary => summary.Failed.ToString(CultureInfo.InvariantCulture)),
        new("Cancel", summary => summary.Canceled.ToString(CultureInfo.InvariantCulture)),
        new("/Sec", summary => summary.PerSecond.ToString("F1", CultureInfo.InvariantCulture)),
        new("Min", summary => Milliseconds(summary.Min)),
        new("Mean", summary => Milliseconds(summary.Mean)),
        new("P50", summary => Milliseconds(summary.P50)),
        new("P95", summary => Milliseconds(summary.P95)),
        new("P99", summary => Milliseconds(summary.P99)),
        new("Max", summary => Milliseconds(summary.Max)),
    ];

    /// <summary>
    /// Describes how the scenario was run, to show above its table.
    /// </summary>
    /// <param name="scenario">The scenario to describe.</param>
    /// <returns>The description as plain text.</returns>
    public static string GetDescription(ScenarioResult scenario)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Completed {scenario.Iterations.Count} of {scenario.RequestedIterations} iterations in {Seconds(scenario.Duration)} with concurrency {scenario.Concurrency}{GetDelay(scenario)}. Times are in milliseconds, for passed results only.");
    }

    // the delay limits the number of requests per second, so results are only comparable when it is known
    private static string GetDelay(ScenarioResult scenario) => scenario switch
    {
        { StepDelay: 0, StepJitter: 0 } => string.Empty,
        { StepJitter: 0 } => string.Create(CultureInfo.InvariantCulture, $" and {scenario.StepDelay} ms between steps"),
        _ => string.Create(CultureInfo.InvariantCulture, $" and {scenario.StepDelay} to {(long)scenario.StepDelay + scenario.StepJitter} ms between steps"),
    };

    /// <summary>
    /// Describes the HTTP requests of a scenario, to show below its table.
    /// </summary>
    /// <param name="scenario">The scenario to describe.</param>
    /// <returns>The description as plain text, or an empty string when no requests were counted.</returns>
    public static string GetRequests(ScenarioResult scenario)
    {
        if (scenario.Requests == 0)
            return string.Empty;

        var perSecond = scenario.Duration > TimeSpan.Zero ? scenario.Requests / scenario.Duration.TotalSeconds : 0;

        return string.Create(CultureInfo.InvariantCulture, $"HTTP requests: {scenario.Requests}, {perSecond:F1} per second");
    }

    /// <summary>
    /// Counts the iterations of all scenarios by outcome.
    /// </summary>
    /// <remarks>
    /// Times are left out, because times of different scenarios cannot be combined.
    /// </remarks>
    /// <param name="report">The report to count the iterations of.</param>
    /// <returns>The total number of iterations, and the number for each outcome as plain text.</returns>
    public static (int Total, string Outcomes) CountIterations(RunReport report)
    {
        var counts = report.Scenarios
            .SelectMany(scenario => scenario.Iterations)
            .CountBy(iteration => iteration.Outcome)
            .ToDictionary();

        var outcomes = string.Create(
            CultureInfo.InvariantCulture,
            $"{counts.GetValueOrDefault(Outcome.Passed)} passed, {counts.GetValueOrDefault(Outcome.Failed)} failed, {counts.GetValueOrDefault(Outcome.Canceled)} canceled");

        return (counts.Values.Sum(), outcomes);
    }

    /// <summary>
    /// Lists the scenarios that have a failed iteration.
    /// </summary>
    /// <param name="report">The report that contains the scenarios.</param>
    /// <returns>The names separated by commas, or an empty string when no scenario failed.</returns>
    public static string GetFailedScenarios(RunReport report)
        => string.Join(", ", report.Scenarios.Where(scenario => scenario.HasFailures).Select(scenario => scenario.Name));

    /// <summary>
    /// Formats a duration in seconds.
    /// </summary>
    /// <param name="duration">The duration to format.</param>
    /// <returns>The seconds with one decimal and the unit.</returns>
    public static string Seconds(TimeSpan duration)
        => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:F1} s");

    private static string Milliseconds(TimeSpan? duration)
        => duration?.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture) ?? "-";
}
