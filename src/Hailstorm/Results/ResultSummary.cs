namespace Hailstorm.Results;

/// <summary>
/// Outcome counts and timings for a step or for whole iterations.
/// </summary>
/// <remarks>
/// Timings include passed results only, because a fast failure would make the API look faster than it is. They are <see langword="null"/> when nothing passed.
/// </remarks>
public sealed class ResultSummary
{
    /// <summary>
    /// The name of the step, or <c>Iteration</c> for whole iterations.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The number of passed results.
    /// </summary>
    public required int Passed { get; init; }

    /// <summary>
    /// The number of failed results.
    /// </summary>
    public required int Failed { get; init; }

    /// <summary>
    /// The number of canceled results.
    /// </summary>
    public required int Canceled { get; init; }

    /// <summary>
    /// The number of passed results per second over the duration of the scenario. Waits between steps lower it.
    /// </summary>
    public required double PerSecond { get; init; }

    /// <summary>
    /// The shortest time.
    /// </summary>
    public TimeSpan? Min { get; init; }

    /// <summary>
    /// The average time.
    /// </summary>
    public TimeSpan? Mean { get; init; }

    /// <summary>
    /// The 50th percentile, or median: half of the passed results took this time or less.
    /// </summary>
    public TimeSpan? P50 { get; init; }

    /// <summary>
    /// The 95th percentile: 95% of the passed results took this time or less.
    /// </summary>
    public TimeSpan? P95 { get; init; }

    /// <summary>
    /// The 99th percentile: 99% of the passed results took this time or less.
    /// </summary>
    public TimeSpan? P99 { get; init; }

    /// <summary>
    /// The longest time.
    /// </summary>
    public TimeSpan? Max { get; init; }

    /// <summary>
    /// Creates a summary from individual results.
    /// </summary>
    /// <param name="name">The name of the summary.</param>
    /// <param name="results">The outcome and time of each result, in any order.</param>
    /// <param name="scenarioDuration">The duration of the scenario, used to calculate <see cref="PerSecond"/>.</param>
    /// <returns>The summary of the results.</returns>
    internal static ResultSummary Create(
        string name,
        IReadOnlyCollection<(Outcome Outcome, TimeSpan Duration)> results,
        TimeSpan scenarioDuration)
    {
        TimeSpan[] passed =
        [
            .. results
                .Where(result => result.Outcome == Outcome.Passed)
                .Select(result => result.Duration)
                .Order()
        ];

        return new ResultSummary
        {
            Name = name,
            Passed = passed.Length,
            Failed = results.Count(result => result.Outcome == Outcome.Failed),
            Canceled = results.Count(result => result.Outcome == Outcome.Canceled),
            PerSecond = scenarioDuration > TimeSpan.Zero ? passed.Length / scenarioDuration.TotalSeconds : 0,
            Min = Percentile(passed, 0),
            Mean = passed.Length > 0 ? TimeSpan.FromTicks((long)passed.Average(duration => duration.Ticks)) : null,
            P50 = Percentile(passed, 50),
            P95 = Percentile(passed, 95),
            P99 = Percentile(passed, 99),
            Max = Percentile(passed, 100),
        };
    }

    // nearest rank: the smallest value that is greater than or equal to the specified percent of all values
    private static TimeSpan? Percentile(TimeSpan[] sorted, int percent)
    {
        if (sorted.Length == 0)
            return null;

        var rank = (int)((((long)sorted.Length * percent) + 99) / 100);

        return sorted[Math.Max(rank, 1) - 1];
    }
}
