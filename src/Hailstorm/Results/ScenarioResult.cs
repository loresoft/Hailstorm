namespace Hailstorm.Results;

/// <summary>
/// The result of all iterations of a scenario.
/// </summary>
public sealed class ScenarioResult
{
    /// <summary>
    /// The name of the scenario.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The number of iterations in the scenario settings. Fewer iterations are completed when the test run is stopped.
    /// </summary>
    public required int RequestedIterations { get; init; }

    /// <summary>
    /// The number of iterations in the scenario settings to run at the same time.
    /// </summary>
    public required int Concurrency { get; init; }

    /// <summary>
    /// The minimum time between steps, in milliseconds.
    /// </summary>
    public int StepDelay { get; init; }

    /// <summary>
    /// The most random time added to each <see cref="StepDelay"/>, in milliseconds.
    /// </summary>
    public int StepJitter { get; init; }

    /// <summary>
    /// The time from the start of the first iteration to the end of the last one, including the waits between steps.
    /// </summary>
    public required TimeSpan Duration { get; init; }

    /// <summary>
    /// The number of requests sent with <see cref="HttpClient"/>, including failed requests. 0 when the scenario does not count them.
    /// </summary>
    public long Requests { get; init; }

    /// <summary>
    /// The names of the steps in the sequence.
    /// </summary>
    public required IReadOnlyList<string> Sequence { get; init; }

    /// <summary>
    /// The results of the iterations that ran, by iteration number.
    /// </summary>
    public required IReadOnlyList<IterationResult> Iterations { get; init; }

    /// <summary>
    /// Indicates whether an iteration failed.
    /// </summary>
    public bool HasFailures => Iterations.Any(iteration => iteration.Outcome == Outcome.Failed);

    /// <summary>
    /// Summarizes each step in sequence order, including steps that never ran.
    /// </summary>
    /// <returns>One summary for each step in <see cref="Sequence"/>.</returns>
    public IReadOnlyList<ResultSummary> SummarizeSteps()
    {
        return
        [
            .. Sequence.Select((name, index) => ResultSummary.Create(
                name: name,
                results: [.. Iterations
                    .Where(iteration => index < iteration.Steps.Count)
                    .Select(iteration => (iteration.Steps[index].Outcome, iteration.Steps[index].Duration))
                ],
                scenarioDuration: Duration))
        ];
    }

    /// <summary>
    /// Summarizes whole iterations. The time of an iteration is the total of its steps.
    /// </summary>
    /// <returns>One summary for all iterations.</returns>
    public ResultSummary SummarizeIterations()
    {
        return ResultSummary.Create(
            name: "Iteration",
            results: [.. Iterations.Select(iteration => (iteration.Outcome, iteration.Duration))],
            scenarioDuration: Duration);
    }

    /// <summary>
    /// Gets the distinct error messages and cancel reasons, most frequent first.
    /// </summary>
    /// <returns>The messages, grouped by step and outcome. Empty when all steps passed.</returns>
    public IReadOnlyList<ResultMessage> GetMessages()
    {
        return
        [
            .. Iterations
                .SelectMany(iteration => iteration.Steps)
                .Where(step => step.Outcome != Outcome.Passed)
                .GroupBy(step => (step.Name, step.Outcome, Message: step.Message ?? string.Empty))
                .Select(group => new ResultMessage(group.Key.Name, group.Key.Outcome, group.Key.Message, group.Count()))
                .OrderByDescending(message => message.Count)
        ];
    }
}
