using System.Reflection;

using Hailstorm.Commands;
using Hailstorm.Reporting;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Spectre.Console;
using Spectre.Console.Cli;

namespace Hailstorm;

/// <summary>
/// Sets up a console application that runs scenarios.
/// </summary>
public static class HailstormHost
{
    /// <summary>
    /// Creates a host builder with standard .NET configuration, the user secrets of the entry assembly, and the Hailstorm services.
    /// </summary>
    /// <remarks>
    /// The <c>--environment</c> and <c>--verbose</c> options are used here, because they are needed to build the host.
    /// The command line is not a configuration source, so that a scenario parameter cannot change another setting.
    /// </remarks>
    /// <param name="args">The command line arguments. Pass the same arguments to <see cref="RunScenariosAsync"/>.</param>
    /// <returns>A builder to register the scenarios and their steps with.</returns>
    public static HostApplicationBuilder CreateBuilder(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var commandLine = CommandLine.Parse(args);

        // find appsettings files when started from another directory, such as with dotnet run --project
        HostApplicationBuilderSettings settings = new()
        {
            EnvironmentName = commandLine.Environment,
            ContentRootPath = AppContext.BaseDirectory,
        };

        var builder = Host.CreateApplicationBuilder(settings);

        // the host loads user secrets in the Development environment only.
        // environment variables are added again so that they override user secrets.
        if (Assembly.GetEntryAssembly() is { } assembly)
        {
            builder.Configuration
                .AddUserSecrets(assembly, optional: true)
                .AddEnvironmentVariables();
        }

        // replaces the default providers, which write to the Windows event log.
        // informational logs, such as each HTTP request, would hide the progress and slow down the test.
        builder.Logging
            .ClearProviders()
            .SetMinimumLevel(commandLine.Verbose ? LogLevel.Information : LogLevel.Warning);

        builder.Services.AddSingleton<ILoggerProvider, SpectreLoggerProvider>();
        builder.Services.AddSingleton<IHostLifetime, HailstormLifetime>();

        if (commandLine.Verbose)
        {
            // the HTTP client logs each request twice, so leave out the outer handler
            builder.Logging
                .AddFilter(nameof(Hailstorm), LogLevel.Debug)
                .AddFilter("System.Net.Http.HttpClient.*.LogicalHandler", LogLevel.Warning);
        }

        builder.Services.AddHailstorm(builder.Configuration);

        return builder;
    }

    /// <summary>
    /// Adds the services that run scenarios. <see cref="CreateBuilder"/> calls this method.
    /// </summary>
    /// <param name="services">The services to add to.</param>
    /// <param name="configuration">The configuration that contains the <see cref="HailstormOptions.SectionName"/> section.</param>
    /// <returns>The same services, so that calls can be chained.</returns>
    public static IServiceCollection AddHailstorm(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<HailstormOptions>()
            .Bind(configuration.GetSection(HailstormOptions.SectionName));

        services.TryAddSingleton(AnsiConsole.Console);

        // created on first use, after all scenarios are registered
        services.TryAddSingleton(_ => new ScenarioRegistry(services));
        services.TryAddSingleton<ScenarioRunner>();
        services.TryAddTransient<RunCommand>();

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportOutput, ConsoleReportOutput>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IReportOutput, MarkdownReportOutput>());

        return services;
    }

    /// <summary>
    /// Starts the host, runs the scenarios selected on the command line, writes the report, and stops the host.
    /// </summary>
    /// <remarks>
    /// Asks which scenarios to run when the command line has none, more than one is registered, and the console is interactive.
    /// All scenarios run when the console is not interactive, such as on a build server.
    /// The host is not started when the command line cannot be parsed or asks for help.
    /// The first Ctrl+C stops the test run and writes the report. The second one ends the process.
    /// </remarks>
    /// <param name="host">The host built from <see cref="CreateBuilder"/>.</param>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The process exit code: 0 when no iteration failed and the run was not stopped, otherwise not 0.</returns>
    public static async Task<int> RunScenariosAsync(this IHost host, string[] args)
    {
        ArgumentNullException.ThrowIfNull(host);

        using var cancellation = new CancellationTokenSource();

        // the first Ctrl+C stops the test and writes the report, the second one ends the process
        void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
        {
            e.Cancel = !cancellation.IsCancellationRequested;
            cancellation.Cancel();
        }

        Console.CancelKeyPress += OnCancelKeyPress;

        try
        {
            TypeRegistrar registrar = new(host.Services);
            var app = new CommandApp<RunCommand>(registrar);

            CommandLine.Configure(app, host.Services.GetRequiredService<IAnsiConsole>());

            return await app.RunAsync(args, cancellation.Token);
        }
        finally
        {
            Console.CancelKeyPress -= OnCancelKeyPress;
        }
    }
}
