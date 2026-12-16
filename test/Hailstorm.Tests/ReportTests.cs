using Hailstorm.Reporting;
using Hailstorm.Results;

using Spectre.Console;

namespace Hailstorm.Tests;

public sealed class ReportTests
{
    private static ScenarioResult CreateScenario(params IterationResult[] iterations) => CreateScenario("Load", iterations);

    private static ScenarioResult CreateScenario(string name, params IterationResult[] iterations) => CreateScenario(name, 0, iterations);

    private static ScenarioResult CreateScenario(string name, long requests, params IterationResult[] iterations) => new()
    {
        Name = name,
        Requests = requests,
        RequestedIterations = iterations.Length,
        Concurrency = 2,
        Duration = TimeSpan.FromSeconds(10),
        Sequence = ["One", "Two"],
        Iterations = iterations,
    };

    private static IterationResult CreateIteration(params (Outcome Outcome, int Milliseconds, string? Message)[] steps) => new()
    {
        Iteration = 1,
        Outcome = steps[^1].Outcome,
        Duration = TimeSpan.FromMilliseconds(steps.Sum(step => step.Milliseconds)),
        Steps = [.. steps.Select((step, index) => new StepResult
        {
            Name = index == 0 ? "One" : "Two",
            Outcome = step.Outcome,
            Duration = TimeSpan.FromMilliseconds(step.Milliseconds),
            Message = step.Message,
        })],
    };

    private static RunReport CreateReport(params ScenarioResult[] scenarios) => new()
    {
        Environment = "Testing",
        Address = new Uri("https://api.example.com"),
        Started = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-6)),
        Duration = TimeSpan.FromSeconds(10),
        Scenarios = scenarios,
    };

    #region SummarizeSteps

    [Fact]
    public void SummarizeSteps_PassedSteps_CalculatesTimings()
    {
        // 1 to 100 ms, in descending order
        var scenario = CreateScenario([.. Enumerable.Range(1, 100).Reverse().Select(value => CreateIteration((Outcome.Passed, value, null)))]);

        var summary = scenario.SummarizeSteps()[0];

        Assert.Equal(100, summary.Passed);
        Assert.Equal(10, summary.PerSecond);
        Assert.Equal(1, summary.Min?.TotalMilliseconds);
        Assert.Equal(50.5, summary.Mean?.TotalMilliseconds);
        Assert.Equal(50, summary.P50?.TotalMilliseconds);
        Assert.Equal(95, summary.P95?.TotalMilliseconds);
        Assert.Equal(99, summary.P99?.TotalMilliseconds);
        Assert.Equal(100, summary.Max?.TotalMilliseconds);
    }

    [Fact]
    public void SummarizeSteps_FailedAndCanceledSteps_AreCountedButNotTimed()
    {
        var scenario = CreateScenario(
            CreateIteration((Outcome.Passed, 10, null), (Outcome.Failed, 500, "broken")),
            CreateIteration((Outcome.Canceled, 900, "stopped")));

        var steps = scenario.SummarizeSteps();

        Assert.Equal((1, 0, 1), (steps[0].Passed, steps[0].Failed, steps[0].Canceled));
        Assert.Equal(10, steps[0].Max?.TotalMilliseconds);
        Assert.Equal((0, 1, 0), (steps[1].Passed, steps[1].Failed, steps[1].Canceled));
        Assert.Null(steps[1].Max);
    }

    [Fact]
    public void SummarizeSteps_StepNeverRan_IsIncluded()
    {
        var scenario = CreateScenario(CreateIteration((Outcome.Failed, 10, "broken")));

        Assert.Equal(["One", "Two"], scenario.SummarizeSteps().Select(step => step.Name));
    }

    #endregion

    #region Format

    [Fact]
    public void Format_Report_WritesSummaryAndTable()
    {
        var markdown = MarkdownReportOutput.Format(CreateReport(CreateScenario(
            CreateIteration((Outcome.Passed, 10, null), (Outcome.Passed, 20, null)))));

        var expected = """
            # Hailstorm Report

            - Result: **Passed**
            - Total iterations: 1 (1 passed, 0 failed, 0 canceled)
            - Environment: Testing
            - Host: https://api.example.com/
            - Started: 2026-01-02 03:04:05 -06:00
            - Duration: 10.0 s

            ## Load

            Completed 1 of 1 iterations in 10.0 s with concurrency 2. Times are in milliseconds, for passed results only.

            | Step | Pass | Fail | Cancel | /Sec | Min | Mean | P50 | P95 | P99 | Max |
            | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
            | One | 1 | 0 | 0 | 0.1 | 10.0 | 10.0 | 10.0 | 10.0 | 10.0 | 10.0 |
            | Two | 1 | 0 | 0 | 0.1 | 20.0 | 20.0 | 20.0 | 20.0 | 20.0 | 20.0 |
            | **Iteration** | **1** | **0** | **0** | **0.1** | **30.0** | **30.0** | **30.0** | **30.0** | **30.0** | **30.0** |

            """;

        Assert.Equal(expected, markdown, ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Format_AddressWithPassword_IsNotWritten()
    {
        var report = new RunReport
        {
            Address = new Uri("https://user:secret@api.example.com:8443/v1/?a=b"),
            Started = DateTimeOffset.Now,
            Duration = TimeSpan.Zero,
            Scenarios = [],
        };

        Assert.Contains("- Host: https://api.example.com:8443/v1/?a=b", MarkdownReportOutput.Format(report));

        // other report outputs use the property
        Assert.Empty(report.Address.UserInfo);
    }

    [Fact]
    public void Format_Failures_GroupsAndEscapesMessages()
    {
        var markdown = MarkdownReportOutput.Format(CreateReport(CreateScenario(
            CreateIteration((Outcome.Failed, 10, "a|b\r\nc")),
            CreateIteration((Outcome.Failed, 10, "a|b\r\nc")))));

        Assert.Contains("- Result: **Failed**", markdown);
        Assert.Contains("| One | Failed | 2 | a\\|b c |", markdown);
    }

    [Fact]
    public void Format_ManyMessages_LimitsList()
    {
        var markdown = MarkdownReportOutput.Format(CreateReport(CreateScenario(
            [.. Enumerable.Range(1, 12).Select(value => CreateIteration((Outcome.Failed, 10, $"error {value}")))])));

        Assert.Equal(10, markdown.Split("| One | Failed |").Length - 1);
        Assert.Contains("2 more messages are not listed.", markdown);
    }

    [Fact]
    public void Format_FailedScenario_ListsNameAndTotals()
    {
        var markdown = MarkdownReportOutput.Format(CreateMixedReport());

        Assert.Contains("- Failed scenarios: Acceptance", markdown);
        Assert.Contains("- Total iterations: 4 (2 passed, 1 failed, 1 canceled)", markdown);
        Assert.Contains("- Total HTTP requests: 75", markdown);
        Assert.Contains("HTTP requests: 60, 6.0 per second", markdown);
    }

    #endregion

    #region Console

    // one failed scenario, and one with a canceled iteration
    private static RunReport CreateMixedReport() => CreateReport(
        CreateScenario("Acceptance", 15, CreateIteration((Outcome.Failed, 10, "broken"))),
        CreateScenario(
            "Load",
            60,
            CreateIteration((Outcome.Passed, 10, null)),
            CreateIteration((Outcome.Passed, 10, null)),
            CreateIteration((Outcome.Canceled, 10, "left"))));

    private static async Task<string[]> WriteConsoleAsync(RunReport report)
    {
        await using var writer = new StringWriter();
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = AnsiSupport.No,
            Out = new AnsiConsoleOutput(writer),
            // a build server, such as GitHub Actions, would override the settings above
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
        });
        console.Profile.Width = 80;

        await new ConsoleReportOutput(console).WriteAsync(report, TestContext.Current.CancellationToken);

        return writer.ToString().Split('\n', StringSplitOptions.TrimEntries);
    }

    [Fact]
    public async Task WriteAsync_FailedScenario_EndsWithTotalsAndName()
    {
        var lines = await WriteConsoleAsync(CreateMixedReport());

        Assert.Equal(
            ["Result: Failed in 10.0 s", "Total iterations: 4 (2 passed, 1 failed, 1 canceled)", "Total HTTP requests: 75", "Failed scenarios: Acceptance", ""],
            lines[^5..]);
        Assert.Contains("HTTP requests: 60, 6.0 per second", lines);
    }

    [Fact]
    public async Task WriteAsync_Passed_DoesNotListFailedScenarios()
    {
        var lines = await WriteConsoleAsync(CreateReport(CreateScenario(CreateIteration((Outcome.Passed, 10, null)))));

        Assert.Contains("Total iterations: 1 (1 passed, 0 failed, 0 canceled)", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("Failed scenarios", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("RejectEmptyCheckout")]
    [InlineData("AStepNameThatIsTooLongToFitNextToTheNumbers")]
    public async Task WriteAsync_NarrowConsole_KeepsNumbersOnOneLine(string name)
    {
        var duration = TimeSpan.FromMilliseconds(1234.5);
        var step = new StepResult { Name = name, Outcome = Outcome.Passed, Duration = duration };

        var scenario = new ScenarioResult
        {
            Name = "Load",
            RequestedIterations = 100_000,
            Concurrency = 1,
            Duration = TimeSpan.FromSeconds(10),
            Sequence = [name],
            Iterations = [.. Enumerable.Range(1, 100_000).Select(iteration => new IterationResult
            {
                Iteration = iteration,
                Outcome = Outcome.Passed,
                Duration = duration,
                Steps = [step],
            })],
        };

        var lines = await WriteConsoleAsync(CreateReport(scenario));

        // the rows of the step and the iteration
        Assert.Equal(2, lines.Count(line =>
            line.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [.., "100000", "0", "0", "10000.0", "1234.5", "1234.5", "1234.5"]));
        Assert.All(lines, line => Assert.True(line.Length <= 80));

        // a line separates the iteration from the steps
        var total = Array.FindIndex(lines, line => line.StartsWith("Iteration", StringComparison.Ordinal));
        Assert.StartsWith("───", lines[total - 1]);
    }

    #endregion
}
