using Hailstorm.Results;

using Spectre.Console;

namespace Hailstorm.Reporting;

/// <summary>
/// Writes the report to the console.
/// </summary>
/// <param name="console">The console to write to.</param>
public sealed class ConsoleReportOutput(IAnsiConsole console) : IReportOutput
{
    // leaves out columns so that the table fits a console that is 80 characters wide, the default for redirected output
    private static readonly ReportColumn[] Columns = [.. ReportTable.Columns.Where(column => column.Header is not ("Min" or "Mean" or "P99"))];

    /// <inheritdoc />
    public Task WriteAsync(RunReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        foreach (var scenario in report.Scenarios)
            WriteScenario(scenario);

        var color = GetColor(report.Outcome);
        var (total, outcomes) = ReportTable.CountIterations(report);

        console.WriteLine();
        console.MarkupLineInterpolated($"Result: [{color}]{report.Outcome}[/] in {ReportTable.Seconds(report.Duration)}");
        console.MarkupLineInterpolated($"Total iterations: {total} ({outcomes})");

        var requests = report.Scenarios.Sum(scenario => scenario.Requests);
        if (requests > 0)
            console.MarkupLineInterpolated($"Total HTTP requests: {requests}");

        // the table of a failed scenario can be far above this line
        var failed = ReportTable.GetFailedScenarios(report);
        if (failed.Length > 0)
            console.MarkupLineInterpolated($"Failed scenarios: [{color}]{failed}[/]");

        return Task.CompletedTask;
    }

    private void WriteScenario(ScenarioResult scenario)
    {
        var table = new Table().SimpleBorder();
        var total = scenario.SummarizeIterations();

        // when the table is too wide, a step name wraps instead of the numbers
        foreach (var (index, column) in Columns.Index())
        {
            table.AddColumn(column.Header, options => options
                .Footer($"[bold]{Markup.Escape(column.GetValue(total))}[/]")
                .Padding(index == 0 ? 0 : 1, 0, 0, 0)
                .Alignment(index == 0 ? Justify.Left : Justify.Right)
                .NoWrap = index > 0);
        }

        foreach (var row in scenario.SummarizeSteps())
            table.AddRow([.. Columns.Select(column => Markup.Escape(column.GetValue(row)))]);

        console.WriteLine();
        console.MarkupLineInterpolated($"[bold]{scenario.Name}[/]");
        console.WriteLine(ReportTable.GetDescription(scenario));
        console.Write(table);

        var requests = ReportTable.GetRequests(scenario);
        if (requests.Length > 0)
            console.WriteLine(requests);

        var messages = scenario.GetMessages();

        foreach (var message in messages.Take(ReportTable.MaxMessages))
        {
            var color = GetColor(message.Outcome);
            console.MarkupLineInterpolated($"[{color}]{message.Outcome}[/] {message.Step} ({message.Count}): {message.Message}");
        }

        if (messages.Count > ReportTable.MaxMessages)
            console.WriteLine($"{messages.Count - ReportTable.MaxMessages} more messages are not listed.");
    }

    private static string GetColor(Outcome outcome) => outcome switch
    {
        Outcome.Passed => "green",
        Outcome.Failed => "red",
        _ => "yellow",
    };
}
