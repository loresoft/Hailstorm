using Spectre.Console;
using Spectre.Console.Cli;

namespace Hailstorm.Commands;

/// <summary>
/// The command line parsing that is shared by the host builder and the run.
/// </summary>
internal static class CommandLine
{
    /// <summary>
    /// Sets up the parsing and the console of an application.
    /// </summary>
    /// <param name="app">The application to set up.</param>
    /// <param name="console">The console to write the help and errors to.</param>
    public static void Configure(ICommandApp app, IAnsiConsole console)
    {
        // a misspelled option would otherwise be ignored, and the test would run with the wrong settings
        app.Configure(config => config
            .SetApplicationName(AppDomain.CurrentDomain.FriendlyName)
            .ConfigureConsole(console)
            .UseStrictParsing());
    }

    /// <summary>
    /// Reads the options without running scenarios, for the ones that are needed to build the host.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The options, or the defaults when the arguments are not valid. The run shows the error.</returns>
    public static RunSettings Parse(string[] args)
    {
        var result = new ParseResult();

        var app = new CommandApp<ParseCommand>().WithData(result);

        AnsiConsoleSettings settings = new() { Out = new AnsiConsoleOutput(TextWriter.Null) };
        IAnsiConsole console = AnsiConsole.Create(settings);

        Configure(app, console);

        app.Run(args);

        return result.Settings;
    }

    private sealed class ParseResult
    {
        public RunSettings Settings { get; set; } = new();
    }

    private sealed class ParseCommand : Command<RunSettings>
    {
        public override int Execute(CommandContext context, RunSettings settings, CancellationToken cancellationToken)
        {
            ((ParseResult)context.Data!).Settings = settings;
            return 0;
        }
    }
}
