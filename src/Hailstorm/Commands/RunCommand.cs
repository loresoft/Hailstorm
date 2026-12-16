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
/// <param name="console">The console to ask for the scenarios and show the progress on.</param>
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

        var scenarios = settings.Scenarios.Length == 0 && registry.Names.Count > 1 && CanPrompt()
            ? await PromptAsync(cancellationToken)
            : registry.Find(settings.Scenarios);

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

    /// <summary>
    /// Indicates whether the user can answer a prompt. A build server or a script would wait forever or fail.
    /// </summary>
    private bool CanPrompt()
    {
        if (!console.Profile.Capabilities.Interactive || !console.Profile.Capabilities.Ansi)
            return false;

        try
        {
            // the capabilities do not tell whether the input is redirected, but this throws when it is
            console.Input.IsKeyAvailable();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private async Task<IReadOnlyList<string>> PromptAsync(CancellationToken cancellationToken)
    {
        // the group selects all scenarios at once, and is not part of the result
        var prompt = new MultiSelectionPrompt<string>()
            .Title("Which scenarios do you want to run?")
            .InstructionsText("[grey](Space to select, Enter to run)[/]")
            .UseConverter(Markup.Escape)
            .AddChoiceGroup("All scenarios", registry.Names);

        return await prompt.ShowAsync(console, cancellationToken);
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
