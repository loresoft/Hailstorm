using Hailstorm.Reporting;
using Hailstorm.Results;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Spectre.Console;
using Spectre.Console.Cli;

namespace Hailstorm.Commands;

/// <summary>
/// Runs scenarios and writes the report.
/// </summary>
/// <param name="host">The host to start before the scenarios run.</param>
/// <param name="lifetime">Stops the run when a hosted service stops the application.</param>
/// <param name="runner">Runs the scenarios.</param>
/// <param name="registry">The registered scenarios.</param>
/// <param name="options">The settings that the command line values are applied to.</param>
/// <param name="outputs">The outputs to write the report to.</param>
/// <param name="console">The console to show the progress on.</param>
internal sealed class RunCommand(
    IHost host,
    IHostApplicationLifetime lifetime,
    ScenarioRunner runner,
    ScenarioRegistry registry,
    IOptions<HailstormOptions> options,
    IEnumerable<IReportOutput> outputs,
    IAnsiConsole console)
    : AsyncCommand<RunSettings>
{
    /// <inheritdoc />
    public override async Task<int> ExecuteAsync(CommandContext context, RunSettings settings, CancellationToken cancellationToken)
    {
        // strict parsing accepts anything after a separate "--", so options there would be ignored
        if (context.Remaining.Raw.Count > 0)
            throw new InvalidOperationException($"Unknown arguments after '--': {string.Join(' ', context.Remaining.Raw)}");

        var scenarios = registry.Find(settings.Scenarios);

        settings.ApplyTo(options.Value, scenarios);

        // after the options are applied, so that hosted services get the same settings as the scenarios
        await host.StartAsync(cancellationToken);

        try
        {
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lifetime.ApplicationStopping);

            return await RunAsync(scenarios, settings.Verbose, stopping.Token);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    private async Task<int> RunAsync(IReadOnlyList<string> scenarios, bool verbose, CancellationToken cancellationToken)
    {
        RunReport report;
        if (verbose)
        {
            report = await runner
                .RunAsync(scenarios, new ConsoleProgressReporter(console), cancellationToken);
        }
        else
        {
            report = await console
                .Progress()
                .Columns(new TaskDescriptionColumn(), new ProgressBarColumn(), new PercentageColumn(), new ElapsedTimeColumn())
                .StartAsync(progress => runner.RunAsync(scenarios, new ConsoleProgressReporter(console, progress), cancellationToken));
        }

        // a stopped run still writes the report
        foreach (var output in outputs)
            await output.WriteAsync(report, CancellationToken.None);

        return report.Outcome == Outcome.Passed ? 0 : 1;
    }
}
