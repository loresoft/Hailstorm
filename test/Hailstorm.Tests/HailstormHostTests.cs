using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Spectre.Console;
using Spectre.Console.Rendering;

namespace Hailstorm.Tests;

public sealed class HailstormHostTests : IDisposable
{
    private readonly string _reportPath = Path.Combine(Path.GetTempPath(), $"hailstorm-{Guid.NewGuid():N}");
    private readonly StringWriter _console = new();
    private readonly DelegateStep _step = new("One");
    private readonly TestHostedService _hostedService = new();

    private bool _isInteractive;
    private TestInput? _input;
    private string[] _otherScenarios = [];

    public void Dispose()
    {
        _console.Dispose();

        if (Directory.Exists(_reportPath))
            Directory.Delete(_reportPath, recursive: true);
    }

    private async Task<int> RunAsync(string[] args, params DelegateStep[] steps)
    {
        args = [.. args, "--output", _reportPath];

        var builder = HailstormHost.CreateBuilder(args);

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Hailstorm:Environment"] = "Local",
            ["Hailstorm:Host"] = "https://localhost",
            ["Hailstorm:Nodes:Primary"] = "https://primary.example.com",
            ["Hailstorm:Scenarios:Test:Iterations"] = "2",
            ["Hailstorm:Scenarios:Test:Parameters:Amount"] = "1",
        });

        builder.Services.AddSingleton<IHostedService>(_hostedService);
        builder.Services.AddTestScenario("Test", steps.Length == 0 ? [_step] : steps);

        foreach (var name in _otherScenarios)
            builder.Services.AddTestScenario(name, _step);

        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = _isInteractive ? AnsiSupport.Yes : AnsiSupport.No,
            Interactive = _isInteractive ? InteractionSupport.Yes : InteractionSupport.No,
            Out = new AnsiConsoleOutput(_console),
            // a build server, such as GitHub Actions, would override the settings above
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
        });

        builder.Services.Replace(ServiceDescriptor.Singleton(_input is null ? console : new TestConsole(console, _input)));

        using var host = builder.Build();

        return await host.RunScenariosAsync(args);
    }

    private string ReadReport() => File.ReadAllText(Assert.Single(Directory.GetFiles(_reportPath, "*.md")));

    [Fact]
    public async Task RunAsync_Passed_ReturnsZeroAndWritesReports()
    {
        var exitCode = await RunAsync([]);

        Assert.Equal(0, exitCode);
        Assert.Equal(2, _step.Contexts.Count);
        Assert.Contains("- Result: **Passed**", ReadReport());
        Assert.Contains("Result: Passed", _console.ToString());
        Assert.Contains(_reportPath, _console.ToString());
    }

    [Fact]
    public async Task RunAsync_Failed_ReturnsOneAndWritesReports()
    {
        var exitCode = await RunAsync([], new DelegateStep("One", _ => throw new InvalidOperationException("[broken]")));

        Assert.Equal(1, exitCode);
        Assert.Contains("[broken]", ReadReport());
        Assert.Contains("[broken]", _console.ToString());
    }

    [Fact]
    public async Task RunAsync_Options_OverrideConfiguration()
    {
        var exitCode = await RunAsync(
            ["test", "-i", "5", "-c", "2", "--delay", "10", "--jitter", "20", "-p", "Amount=3", "--parameter", "Token=a=b==", "--node", "Primary", "--environment", "local"]);

        Assert.Equal(0, exitCode);
        Assert.Equal(5, _step.Contexts.Count);

        var parameters = _step.Contexts.First().Parameters;
        Assert.Equal("3", parameters["Amount"]);
        Assert.Equal("a=b==", parameters["Token"]);

        Assert.Contains("with concurrency 2 and 10 to 30 ms between steps.", ReadReport());
        Assert.Contains("- Host: https://primary.example.com/", ReadReport());
    }

    [Fact]
    public async Task RunAsync_ShortOptions_OverrideConfiguration()
    {
        var exitCode = await RunAsync(["-n", "Primary", "-d", "10", "-j", "20", "-e", "local"]);

        Assert.Equal(0, exitCode);
        Assert.Contains("and 10 to 30 ms between steps.", ReadReport());
        Assert.Contains("- Host: https://primary.example.com/", ReadReport());
    }

    [Fact]
    public async Task RunAsync_ShortHostOption_IsNotHelp()
    {
        var exitCode = await RunAsync(["-H", "https://other.example.com"]);

        Assert.Equal(0, exitCode);
        Assert.Contains("- Host: https://other.example.com/", ReadReport());
    }

    [Theory]
    [InlineData("-v")]
    [InlineData("--verbose")]
    [InlineData("--verbose=true")]
    [InlineData("-v=true")]
    public async Task RunAsync_Verbose_LogsStepsAndExceptions(string option)
    {
        await RunAsync(
            [option],
            new DelegateStep("One", context =>
            {
                context.Logger.LogDebug("from the step");
                return Task.CompletedTask;
            }),
            new DelegateStep("Two", _ => throw new InvalidOperationException("broken")));

        var output = _console.ToString();

        Assert.Contains("[Debug] Test: from the step", output);
        Assert.Contains("Iteration 2, One: Passed in", output);
        Assert.Contains("Iteration 2, Two: Failed in", output);
        Assert.Contains("System.InvalidOperationException: broken", output);

        // all logs are written before the report
        Assert.True(output.LastIndexOf("[Debug]", StringComparison.Ordinal) < output.IndexOf("Completed 2 of 2", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false, "--verbose")]
    [InlineData(false, "--verbose=true")]
    [InlineData(true, "--verbose=false")]
    public async Task RunAsync_InteractiveConsole_ShowsProgressBarUnlessVerbose(bool expected, params string[] args)
    {
        _isInteractive = true;

        await RunAsync(args);

        Assert.Equal(expected, _console.ToString().Contains("100%", StringComparison.Ordinal));
        Assert.Contains("Completed 2 of 2", _console.ToString());
    }

    [Fact]
    public async Task RunAsync_NotVerbose_LogsWarningsOnly()
    {
        await RunAsync([], new DelegateStep("One", context =>
        {
            context.Logger.LogInformation("not shown");
            context.Logger.LogWarning("shown");
            return Task.CompletedTask;
        }));

        Assert.Contains("[Warning] Test: shown", _console.ToString());
        Assert.DoesNotContain("not shown", _console.ToString());
        Assert.DoesNotContain("One: Passed in", _console.ToString());
    }

    [Fact]
    public void CreateBuilder_OptionAfterVerbose_IsNotUsedAsItsValue()
    {
        var builder = HailstormHost.CreateBuilder(["--verbose", "--environment", "Testing"]);

        Assert.Equal("Testing", builder.Environment.EnvironmentName);
    }

    [Theory]
    [InlineData("--environment", "Testing")]
    [InlineData("--environment=Testing")]
    [InlineData("-e", "Testing")]
    [InlineData("-e=Testing")]
    public void CreateBuilder_Environment_IsUsedByHost(params string[] args)
    {
        Assert.Equal("Testing", HailstormHost.CreateBuilder(args).Environment.EnvironmentName);
    }

    [Theory]
    [InlineData("-p", "environment=Testing")]
    [InlineData("-p=environment=Testing")]
    [InlineData("--parameter", "environment=Testing")]
    public void CreateBuilder_Parameter_DoesNotChangeEnvironment(params string[] args)
    {
        var expected = HailstormHost.CreateBuilder([]).Environment.EnvironmentName;

        Assert.Equal(expected, HailstormHost.CreateBuilder(args).Environment.EnvironmentName);
    }

    [Fact]
    public void CreateBuilder_Parameter_IsNotAConfigurationKey()
    {
        var builder = HailstormHost.CreateBuilder(["-p", "ApiKey=value", "-p", "Hailstorm:Host=https://other.example.com"]);

        Assert.Null(builder.Configuration["ApiKey"]);
        Assert.Null(builder.Configuration["Hailstorm:Host"]);
    }

    [Fact]
    public async Task RunAsync_OptionsWithEqualsSign_OverrideConfiguration()
    {
        var exitCode = await RunAsync(["-i=5", "-p=Amount=3", "--host=https://other.example.com/v1"]);

        Assert.Equal(0, exitCode);
        Assert.Equal(5, _step.Contexts.Count);
        Assert.Equal("3", _step.Contexts.First().Parameters["Amount"]);
        Assert.Contains("- Host: https://other.example.com/v1/", ReadReport());
    }

    [Theory]
    [InlineData("Missing")]
    [InlineData("--environment", "Missing")]
    [InlineData("--node", "Missing")]
    [InlineData("--host", "relative")]
    [InlineData("--host", "localhost:5080")]
    [InlineData("--host", "/path")]
    [InlineData("--host", "ftp://localhost")]
    [InlineData("--hosts", "https://localhost")]
    [InlineData("--iteration", "5")]
    [InlineData("-x")]
    [InlineData("--", "--iterations", "5")]
    [InlineData("--host", "https://localhost", "--node", "Primary")]
    [InlineData("--parameter", "NoValue")]
    [InlineData("--iterations", "0")]
    [InlineData("--delay", "-1")]
    public async Task RunAsync_InvalidOption_ReturnsErrorWithoutRunning(params string[] args)
    {
        var exitCode = await RunAsync(args);

        Assert.NotEqual(0, exitCode);
        Assert.Empty(_step.Contexts);
        Assert.Contains("Error", _console.ToString());
    }

    [Fact]
    public async Task RunAsync_UnknownOption_DoesNotStartHostedService()
    {
        await RunAsync(["--hosts", "https://localhost"]);

        Assert.Empty(_hostedService.Events);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task RunAsync_Help_ShowsOptionsOnceWithoutRunning(string option)
    {
        var exitCode = await RunAsync([option]);

        Assert.Equal(0, exitCode);
        Assert.Empty(_step.Contexts);
        Assert.Empty(_hostedService.Events);
        Assert.Equal(2, _console.ToString().Split("--concurrency").Length);
    }

    [Fact]
    public async Task RunAsync_HostedService_IsStartedBeforeStepsAndStoppedAfterReport()
    {
        _hostedService.Stopping = () => Assert.Contains("Result: Passed", _console.ToString());

        var exitCode = await RunAsync([], new DelegateStep("One", _ =>
        {
            Assert.Equal(["started"], _hostedService.Events);
            return Task.CompletedTask;
        }));

        Assert.Equal(0, exitCode);
        Assert.Equal(["started", "stopped"], _hostedService.Events);
    }

    [Fact]
    public async Task RunAsync_RunThrows_StopsHostedService()
    {
        var exitCode = await RunAsync(["--delay", "-1"]);

        Assert.NotEqual(0, exitCode);
        Assert.Equal(["started", "stopped"], _hostedService.Events);
    }

    [Fact]
    public async Task RunAsync_ApplicationStopped_StopsRunAndWritesReport()
    {
        // such as a background service that fails
        var exitCode = await RunAsync(["-i", "100"], new DelegateStep("One", async context =>
        {
            context.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
        }));

        Assert.Equal(1, exitCode);
        Assert.Contains("- Result: **Canceled**", ReadReport());
    }

    [Theory]
    // the first choice selects all scenarios
    [InlineData(new[] { ConsoleKey.Spacebar, ConsoleKey.Enter }, new[] { "Test", "[Other]", "Third" })]
    [InlineData(new[] { ConsoleKey.DownArrow, ConsoleKey.DownArrow, ConsoleKey.Spacebar, ConsoleKey.Enter }, new[] { "[Other]" })]
    // a selection is required, so the first Enter is ignored
    [InlineData(new[] { ConsoleKey.Enter, ConsoleKey.DownArrow, ConsoleKey.Spacebar, ConsoleKey.Enter }, new[] { "Test" })]
    public async Task RunAsync_NoScenarioOnInteractiveConsole_RunsSelected(ConsoleKey[] keys, string[] expected)
    {
        _isInteractive = true;
        _input = new TestInput(keys);
        _otherScenarios = ["[Other]", "Third"];

        var exitCode = await RunAsync([]);

        Assert.Equal(0, exitCode);
        Assert.Contains("Which scenarios", _console.ToString());
        Assert.Equal(expected, _step.Contexts.Select(context => context.Scenario).Distinct());
    }

    [Fact]
    public async Task RunAsync_ScenarioOnInteractiveConsole_DoesNotAsk()
    {
        _isInteractive = true;
        _input = new TestInput();
        _otherScenarios = ["Other"];

        var exitCode = await RunAsync(["other"]);

        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Which scenarios", _console.ToString());
        Assert.Equal("Other", Assert.Single(_step.Contexts).Scenario);
    }

    [Fact]
    public async Task RunAsync_SingleScenarioOnInteractiveConsole_DoesNotAsk()
    {
        _isInteractive = true;
        _input = new TestInput();

        var exitCode = await RunAsync([]);

        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Which scenarios", _console.ToString());
        Assert.Equal(2, _step.Contexts.Count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task RunAsync_NoScenarioAndInputNotAvailable_RunsAll(bool isInteractive, bool isRedirected)
    {
        _isInteractive = isInteractive;
        _input = new TestInput() { IsRedirected = isRedirected };
        _otherScenarios = ["Other"];

        var exitCode = await RunAsync([]);

        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Which scenarios", _console.ToString());
        Assert.Equal(["Test", "Other"], _step.Contexts.Select(context => context.Scenario).Distinct());
    }

    [Fact]
    public async Task RunAsync_PromptCanceled_ReturnsErrorWithoutRunning()
    {
        _isInteractive = true;
        _input = new TestInput() { IsCanceled = true };
        _otherScenarios = ["Other"];

        var exitCode = await RunAsync([]);

        Assert.NotEqual(0, exitCode);
        Assert.Empty(_step.Contexts);
        Assert.Empty(_hostedService.Events);
    }

    /// <summary>
    /// Presses the specified keys. The default input would read from the console of the test runner.
    /// </summary>
    private sealed class TestInput(params ConsoleKey[] keys) : IAnsiConsoleInput
    {
        private readonly Queue<ConsoleKey> _keys = new(keys);

        public bool IsRedirected { get; init; }

        public bool IsCanceled { get; init; }

        public bool IsKeyAvailable()
            => IsRedirected ? throw new InvalidOperationException("The input is redirected.") : _keys.Count > 0;

        public ConsoleKeyInfo? ReadKey(bool intercept)
            => IsCanceled
                ? throw new OperationCanceledException()
                : new ConsoleKeyInfo('\0', _keys.Dequeue(), shift: false, alt: false, control: false);

        public Task<ConsoleKeyInfo?> ReadKeyAsync(bool intercept, CancellationToken cancellationToken)
            => Task.FromResult(ReadKey(intercept));
    }

    /// <summary>
    /// A console with another input.
    /// </summary>
    private sealed class TestConsole(IAnsiConsole console, IAnsiConsoleInput input) : IAnsiConsole
    {
        public Profile Profile => console.Profile;

        public IAnsiConsoleCursor Cursor => console.Cursor;

        public IAnsiConsoleInput Input => input;

        public IExclusivityMode ExclusivityMode => console.ExclusivityMode;

        public RenderPipeline Pipeline => console.Pipeline;

        public void Clear(bool home) => console.Clear(home);

        public void Write(IRenderable renderable) => console.Write(renderable);

        public void WriteAnsi(Action<AnsiWriter> action) => console.WriteAnsi(action);
    }

    private sealed class TestHostedService : IHostedService
    {
        public List<string> Events { get; } = [];

        public Action? Stopping { get; set; }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            Events.Add("started");
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            Stopping?.Invoke();
            Events.Add("stopped");
            return Task.CompletedTask;
        }
    }
}
