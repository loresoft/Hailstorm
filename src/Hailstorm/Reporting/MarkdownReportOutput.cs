using System.Globalization;
using System.Text;

using Hailstorm.Results;

using Microsoft.Extensions.Options;

using Spectre.Console;

namespace Hailstorm.Reporting;

/// <summary>
/// Writes the report to a markdown file in <see cref="HailstormOptions.ReportPath"/>.
/// </summary>
/// <remarks>
/// Parameters are not written to the report because they can contain secrets.
/// </remarks>
/// <param name="options">The settings that contain the report directory.</param>
/// <param name="console">The console to write the path of the file to.</param>
public sealed class MarkdownReportOutput(IOptions<HailstormOptions> options, IAnsiConsole console) : IReportOutput
{
    /// <inheritdoc />
    public async Task WriteAsync(RunReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        var fileName = string.Create(CultureInfo.InvariantCulture, $"hailstorm-{report.Started:yyyyMMdd-HHmmss-fff}.md");
        var directory = Directory.CreateDirectory(options.Value.ReportPath);
        var path = Path.Combine(directory.FullName, fileName);

        var contents = Format(report);
        await File.WriteAllTextAsync(path, contents, cancellationToken);

        // written directly because the console would wrap a long path
        await console.Profile.Out.Writer.WriteLineAsync($"Report: {path}".AsMemory(), cancellationToken);
    }

    /// <summary>
    /// Formats the report as markdown.
    /// </summary>
    /// <param name="report">The report to format.</param>
    /// <returns>The markdown text.</returns>
    public static string Format(RunReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        var builder = new StringBuilder();

        builder.AppendLine("# Hailstorm Report");
        builder.AppendLine();
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Result: **{report.Outcome}**");

        var failed = ReportTable.GetFailedScenarios(report);
        if (failed.Length > 0)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Failed scenarios: {failed}");

        var (total, outcomes) = ReportTable.CountIterations(report);
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Total iterations: {total} ({outcomes})");

        var requests = report.Scenarios.Sum(scenario => scenario.Requests);
        if (requests > 0)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Total HTTP requests: {requests}");

        if (!string.IsNullOrWhiteSpace(report.Environment))
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Environment: {report.Environment}");

        if (report.Address is not null)
            builder.AppendLine(CultureInfo.InvariantCulture, $"- Host: {report.Address}");

        builder.AppendLine(CultureInfo.InvariantCulture, $"- Started: {report.Started:yyyy-MM-dd HH:mm:ss zzz}");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- Duration: {ReportTable.Seconds(report.Duration)}");

        foreach (var scenario in report.Scenarios)
            AppendScenario(builder, scenario);

        return builder.ToString();
    }

    private static void AppendScenario(StringBuilder builder, ScenarioResult scenario)
    {
        builder.AppendLine();
        builder.AppendLine(CultureInfo.InvariantCulture, $"## {scenario.Name}");
        builder.AppendLine();
        builder.AppendLine(ReportTable.GetDescription(scenario));
        builder.AppendLine();

        AppendRow(builder, ReportTable.Columns.Select(column => column.Header));
        AppendRow(builder, ReportTable.Columns.Select((_, index) => index == 0 ? "---" : "---:"));

        foreach (var row in scenario.SummarizeSteps())
            AppendRow(builder, ReportTable.Columns.Select(column => Escape(column.GetValue(row))));

        var total = scenario.SummarizeIterations();
        AppendRow(builder, ReportTable.Columns.Select(column => $"**{column.GetValue(total)}**"));

        var requests = ReportTable.GetRequests(scenario);
        if (requests.Length > 0)
        {
            builder.AppendLine();
            builder.AppendLine(requests);
        }

        var messages = scenario.GetMessages();
        if (messages.Count == 0)
            return;

        builder.AppendLine();
        builder.AppendLine("### Messages");
        builder.AppendLine();

        AppendRow(builder, ["Step", "Outcome", "Count", "Message"]);
        AppendRow(builder, ["---", "---", "---:", "---"]);

        foreach (var message in messages.Take(ReportTable.MaxMessages))
        {
            AppendRow(builder,
            [
                Escape(message.Step),
                message.Outcome.ToString(),
                message.Count.ToString(CultureInfo.InvariantCulture),
                Escape(message.Message),
            ]);
        }

        if (messages.Count <= ReportTable.MaxMessages)
            return;

        builder.AppendLine();
        builder.AppendLine(CultureInfo.InvariantCulture, $"{messages.Count - ReportTable.MaxMessages} more messages are not listed.");
    }

    private static void AppendRow(StringBuilder builder, IEnumerable<string> cells)
        => builder.Append("| ").AppendJoin(" | ", cells).AppendLine(" |");

    // keep the text in one table cell
    private static string Escape(string value)
        => value.ReplaceLineEndings(" ").Replace("|", "\\|", StringComparison.Ordinal);
}
