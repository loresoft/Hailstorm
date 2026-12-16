using System.ComponentModel;

using Spectre.Console;
using Spectre.Console.Cli;

namespace Hailstorm.Commands;

/// <summary>
/// Command line options. These override the values from configuration.
/// </summary>
internal sealed class RunSettings : CommandSettings
{
    [CommandArgument(0, "[SCENARIOS]")]
    [Description("Names of the scenarios to run. Asks for them when omitted, or runs all scenarios when the console is not interactive")]
    public string[] Scenarios { get; set; } = [];

    // also used by the host builder, which loads the matching appsettings file
    [CommandOption("-e|--environment <NAME>")]
    [Description("Environment to test. Loads appsettings.<NAME>.json")]
    public string? Environment { get; set; }

    // uppercase, because -h shows the help
    [CommandOption("-H|--host <URL>")]
    [Description("Address of the API to test")]
    public string? Host { get; set; }

    [CommandOption("-n|--node <NAME>")]
    [Description("Configured node to test instead of the host")]
    public string? Node { get; set; }

    [CommandOption("-i|--iterations <COUNT>")]
    [Description("Total number of iterations for each scenario")]
    public int? Iterations { get; set; }

    [CommandOption("-c|--concurrency <COUNT>")]
    [Description("Number of iterations to run at the same time")]
    public int? Concurrency { get; set; }

    [CommandOption("-d|--delay <MILLISECONDS>")]
    [Description("Minimum time to wait between steps")]
    public int? Delay { get; set; }

    [CommandOption("-j|--jitter <MILLISECONDS>")]
    [Description("Most random time to add to each delay")]
    public int? Jitter { get; set; }

    [CommandOption("-p|--parameter <PARAMETER>")]
    [Description("Scenario parameter as NAME=VALUE. Can be repeated")]
    public string[] Parameters { get; set; } = [];

    [CommandOption("-o|--output <DIRECTORY>")]
    [Description("Directory for the markdown report")]
    public string? Output { get; set; }

    // also used by the host builder, which sets up logging
    [CommandOption("-v|--verbose")]
    [Description("Logs each step and HTTP request, and the details of errors")]
    public bool Verbose { get; set; }

    /// <inheritdoc />
    public override ValidationResult Validate()
    {
        if (Host is not null && Node is not null)
            return ValidationResult.Error("Use --host or --node, not both.");

        if (Host is not null && !(Uri.TryCreate(Host, UriKind.Absolute, out var host) && HailstormOptions.IsHttpAddress(host)))
            return ValidationResult.Error("--host must be an absolute URL that starts with http:// or https://.");

        if (Parameters.Any(parameter => parameter.IndexOf('=', StringComparison.Ordinal) < 1))
            return ValidationResult.Error("--parameter must be NAME=VALUE.");

        return ValidationResult.Success();
    }

    /// <summary>
    /// Applies the command line values to the options for the selected scenarios.
    /// </summary>
    /// <param name="options">The options to change.</param>
    /// <param name="scenarios">The names of the selected scenarios.</param>
    /// <exception cref="InvalidOperationException">The specified environment is not the configured environment.</exception>
    public void ApplyTo(HailstormOptions options, IEnumerable<string> scenarios)
    {
        // a misspelled environment would otherwise run against the default host
        if (Environment is not null && !string.Equals(Environment, options.Environment, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Environment '{Environment}' is not configured. Add appsettings.{Environment}.json with {HailstormOptions.SectionName}:{nameof(HailstormOptions.Environment)} set to '{Environment}'.");

        if (Host is not null)
        {
            options.Host = new Uri(Host);
            options.Node = null;
        }

        options.Node = Node ?? options.Node;
        options.ReportPath = Output ?? options.ReportPath;

        foreach (var name in scenarios)
        {
            if (!options.Scenarios.TryGetValue(name, out var scenario))
                options.Scenarios[name] = scenario = new ScenarioOptions();

            scenario.Iterations = Iterations ?? scenario.Iterations;
            scenario.Concurrency = Concurrency ?? scenario.Concurrency;
            scenario.StepDelay = Delay ?? scenario.StepDelay;
            scenario.StepJitter = Jitter ?? scenario.StepJitter;

            foreach (var parameter in Parameters)
            {
                var separator = parameter.IndexOf('=', StringComparison.Ordinal);
                scenario.Parameters[parameter[..separator]] = parameter[(separator + 1)..];
            }
        }
    }
}
