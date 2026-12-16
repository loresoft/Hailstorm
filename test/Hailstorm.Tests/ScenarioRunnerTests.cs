using Hailstorm.Results;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hailstorm.Tests;

public sealed class ScenarioRunnerTests
{
    private readonly TestReporter _reporter = new();

    private async Task<RunReport> RunAsync(
        Action<IServiceCollection> configure,
        Dictionary<string, string?>? settings = null,
        string[]? names = null,
        CancellationToken? cancellationToken = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddHailstorm(configuration);
        configure(services);

        await using var provider = services.BuildServiceProvider();

        return await provider
            .GetRequiredService<ScenarioRunner>()
            .RunAsync(names, _reporter, cancellationToken ?? TestContext.Current.CancellationToken);
    }

    #region Scenario selection

    [Fact]
    public async Task RunAsync_NoNames_RunsAllScenariosInRegistrationOrder()
    {
        var report = await RunAsync(services => services
            .AddTestScenario("Second", new DelegateStep("One"))
            .AddTestScenario("First", new DelegateStep("One")));

        Assert.Equal(["Second", "First"], report.Scenarios.Select(scenario => scenario.Name));
        Assert.Equal(Outcome.Passed, report.Outcome);
    }

    [Fact]
    public async Task RunAsync_NamedScenario_RunsOnlyThatScenario()
    {
        var other = new DelegateStep("One");

        var report = await RunAsync(
            services => services
                .AddTestScenario("First", other)
                .AddTestScenario("Second", new DelegateStep("One")),
            names: ["second"]);

        Assert.Equal("Second", Assert.Single(report.Scenarios).Name);
        Assert.Empty(other.Contexts);
    }

    [Fact]
    public async Task RunAsync_UnknownScenario_ThrowsWithAvailableNames()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            services => services.AddTestScenario("First", new DelegateStep("One")),
            names: ["Missing"]));

        Assert.Contains("'Missing'", error.Message);
        Assert.Contains("First", error.Message);
    }

    [Fact]
    public async Task RunAsync_NoScenarios_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(_ => { }));
    }

    [Fact]
    public async Task RunAsync_ScenarioWithoutSteps_Throws()
    {
        // steps of another scenario must not be used
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            services => services
                .AddTestScenario("Empty")
                .AddTestScenario("Other", new DelegateStep("One"))));

        Assert.Contains("'Empty' has no steps", error.Message);
    }

    #endregion

    #region Sequence

    [Fact]
    public async Task RunAsync_NoSequenceSetting_RunsStepsInRegistrationOrder()
    {
        var last = new DelegateStep("C");

        await RunAsync(services => services.AddTestScenario("Test", new DelegateStep("B"), new DelegateStep("A"), last));

        Assert.Equal(["B", "A", "C"], Assert.Single(last.Contexts).State.Executed);
    }

    [Fact]
    public async Task RunAsync_StepOrder_RunsLowestFirstAndKeepsRegistrationOrderForTheRest()
    {
        var last = new DelegateStep("Last", order: 10);

        var report = await RunAsync(services => services.AddTestScenario(
            "Test",
            last,
            new DelegateStep("B"),
            new DelegateStep("A"),
            new DelegateStep("First", order: -1),
            new DelegateStep("C")));

        Assert.Equal(["First", "B", "A", "C", "Last"], Assert.Single(last.Contexts).State.Executed);
        Assert.Equal(["First", "B", "A", "C", "Last"], Assert.Single(report.Scenarios).Sequence);
    }

    [Fact]
    public async Task RunAsync_SequenceSettingWithStepOrder_UsesSequenceSetting()
    {
        var first = new DelegateStep("A", order: 2);

        await RunAsync(
            services => services.AddTestScenario("Test", first, new DelegateStep("B", order: 1)),
            settings: new()
            {
                ["Hailstorm:Scenarios:Test:Sequence:0"] = "A",
                ["Hailstorm:Scenarios:Test:Sequence:1"] = "B",
            });

        Assert.Equal(["A", "B"], Assert.Single(first.Contexts).State.Executed);
    }

    [Fact]
    public async Task RunAsync_SequenceSetting_RunsNamedStepsInThatOrder()
    {
        var first = new DelegateStep("A");
        var skipped = new DelegateStep("B");

        var report = await RunAsync(
            services => services.AddTestScenario("Test", first, skipped, new DelegateStep("C")),
            settings: new()
            {
                ["Hailstorm:Scenarios:Test:Sequence:0"] = "c",
                ["Hailstorm:Scenarios:Test:Sequence:1"] = "A",
                ["Hailstorm:Scenarios:Test:Sequence:2"] = "C",
            });

        Assert.Equal(["C", "A", "C"], Assert.Single(first.Contexts).State.Executed);
        Assert.Equal(["C", "A", "C"], Assert.Single(report.Scenarios).Sequence);
        Assert.Empty(skipped.Contexts);
    }

    [Fact]
    public async Task RunAsync_SequenceWithUnknownStep_ThrowsWithAvailableNames()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A")),
            settings: new() { ["Hailstorm:Scenarios:Test:Sequence:0"] = "Missing" }));

        Assert.Contains("'Missing'", error.Message);
        Assert.Contains("Available steps: A", error.Message);
    }

    [Fact]
    public async Task RunAsync_FailedStep_SkipsRemainingStepsAndFailsRun()
    {
        var skipped = new DelegateStep("C");

        var report = await RunAsync(services => services.AddTestScenario(
            "Test",
            new DelegateStep("A"),
            new DelegateStep("B", _ => throw new InvalidOperationException("broken")),
            skipped));

        var scenario = Assert.Single(report.Scenarios);
        var iteration = Assert.Single(scenario.Iterations);

        Assert.Equal(Outcome.Failed, report.Outcome);
        Assert.Equal(Outcome.Failed, iteration.Outcome);
        Assert.Equal([Outcome.Passed, Outcome.Failed], iteration.Steps.Select(step => step.Outcome));
        Assert.Empty(skipped.Contexts);

        Assert.Equal(new ResultMessage("B", Outcome.Failed, "broken", 1), Assert.Single(scenario.GetMessages()));
    }

    [Fact]
    public async Task RunAsync_FailedIteration_ContinuesWithOtherIterations()
    {
        var report = await RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A", context => context.Iteration == 2
                ? throw new InvalidOperationException("broken")
                : Task.CompletedTask)),
            settings: new() { ["Hailstorm:Scenarios:Test:Iterations"] = "3" });

        Assert.Equal(
            [Outcome.Passed, Outcome.Failed, Outcome.Passed],
            Assert.Single(report.Scenarios).Iterations.Select(iteration => iteration.Outcome));
    }

    #endregion

    #region Cancellation

    [Fact]
    public async Task RunAsync_StepCancels_SkipsRemainingStepsWithoutFailing()
    {
        var skipped = new DelegateStep("B");

        var report = await RunAsync(
            services => services.AddTestScenario(
                "Test",
                new DelegateStep("A", context =>
                {
                    if (context.Iteration == 1)
                        context.Cancel("not needed");

                    return Task.CompletedTask;
                }),
                skipped),
            settings: new() { ["Hailstorm:Scenarios:Test:Iterations"] = "2" });

        var scenario = Assert.Single(report.Scenarios);

        Assert.Equal(Outcome.Passed, report.Outcome);
        Assert.Equal([Outcome.Canceled, Outcome.Passed], scenario.Iterations.Select(iteration => iteration.Outcome));
        Assert.Equal(2, Assert.Single(skipped.Contexts).Iteration);
        Assert.Equal("not needed", Assert.Single(scenario.GetMessages()).Message);
    }

    [Fact]
    public async Task RunAsync_RunStopped_ReturnsCompletedIterations()
    {
        using var cancellation = new CancellationTokenSource();
        var neverStarted = new DelegateStep("A");

        var report = await RunAsync(
            services => services
                .AddTestScenario("First", new DelegateStep("A", async context =>
                {
                    if (context.Iteration < 3)
                        return;

                    await cancellation.CancelAsync();
                    await Task.Delay(Timeout.Infinite, context.CancellationToken);
                }))
                .AddTestScenario("Second", neverStarted),
            settings: new() { ["Hailstorm:Scenarios:First:Iterations"] = "100" },
            cancellationToken: cancellation.Token);

        var scenario = Assert.Single(report.Scenarios);

        Assert.True(report.IsStopped);
        Assert.Equal(Outcome.Canceled, report.Outcome);
        Assert.Equal(
            [Outcome.Passed, Outcome.Passed, Outcome.Canceled],
            scenario.Iterations.Select(iteration => iteration.Outcome));
        Assert.Empty(neverStarted.Contexts);
    }

    [Fact]
    public async Task RunAsync_RunStoppedAndClientWrapsCancellation_IsCanceled()
    {
        using var cancellation = new CancellationTokenSource();

        var report = await RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A", async _ =>
            {
                // a gRPC client throws its own exception, without an inner one
                await cancellation.CancelAsync();
                throw new InvalidOperationException("Call canceled by the client.");
            })),
            cancellationToken: cancellation.Token);

        var scenario = Assert.Single(report.Scenarios);

        Assert.Equal(Outcome.Canceled, report.Outcome);
        Assert.Equal(new ResultMessage("A", Outcome.Canceled, "The test run was stopped.", 1), Assert.Single(scenario.GetMessages()));
    }

    [Fact]
    public async Task RunAsync_CreateStateThrows_StopsOtherWorkers()
    {
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // the first iteration only ends when its token is canceled
        var step = new DelegateStep("A", async context =>
        {
            waiting.TrySetResult();
            await Task.Delay(Timeout.Infinite, context.CancellationToken);
        });

        var run = RunAsync(
            services => services
                .AddKeyedSingleton<IScenario>("Test", new ThrowingScenario(waiting.Task))
                .AddKeyedSingleton<ISequenceStep<TestState>>("Test", step),
            settings: new()
            {
                ["Hailstorm:Scenarios:Test:Iterations"] = "1000",
                ["Hailstorm:Scenarios:Test:Concurrency"] = "2",
            });

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => run.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        Assert.Equal("broken", error.Message);
        Assert.Single(step.Contexts);
    }

    // throws for the second iteration, after the step of the first one has started
    private sealed class ThrowingScenario(Task started) : Scenario<TestState>
    {
        private int _count;

        protected override TestState CreateState(ScenarioParameters parameters)
        {
            if (Interlocked.Increment(ref _count) == 1)
                return new TestState();

            started.Wait(TimeSpan.FromSeconds(30));
            throw new InvalidOperationException("broken");
        }
    }

    [Fact]
    public async Task RunAsync_StepTimesOut_IsFailure()
    {
        // HttpClient reports a timeout as a canceled task
        var report = await RunAsync(services => services.AddTestScenario(
            "Test",
            new DelegateStep("A", _ => throw new TaskCanceledException("timeout"))));

        Assert.Equal(Outcome.Failed, report.Outcome);
    }

    #endregion

    #region Iterations and concurrency

    [Fact]
    public async Task RunAsync_IterationsAndConcurrency_RunsEachIterationOnceAtConfiguredConcurrency()
    {
        const int concurrency = 4;

        var active = 0;
        var peak = 0;
        var allActive = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var step = new DelegateStep("A", async context =>
        {
            var current = Interlocked.Increment(ref active);
            InterlockedMax(ref peak, current);

            // the first iterations wait for each other, which only completes when they run at the same time
            if (current == concurrency)
                allActive.TrySetResult();

            await allActive.Task.WaitAsync(TimeSpan.FromSeconds(30), context.CancellationToken);
            await Task.Yield();

            Interlocked.Decrement(ref active);
        });

        var report = await RunAsync(
            services => services.AddTestScenario("Test", step),
            settings: new()
            {
                ["Hailstorm:Scenarios:Test:Iterations"] = "50",
                ["Hailstorm:Scenarios:Test:Concurrency"] = "4",
            });

        Assert.Equal(Outcome.Passed, report.Outcome);
        Assert.Equal(concurrency, peak);
        Assert.Equal(Enumerable.Range(1, 50), step.Contexts.Select(context => context.Iteration).Order());
        Assert.Equal(50, step.Contexts.Select(context => context.State).Distinct().Count());
        Assert.Equal(("Test", 50), Assert.Single(_reporter.Started));
        Assert.Equal(50, _reporter.Completed);
    }

    [Theory]
    [InlineData("Iterations", "0")]
    [InlineData("Concurrency", "0")]
    [InlineData("StepDelay", "-1")]
    [InlineData("StepJitter", "-1")]
    public async Task RunAsync_InvalidSetting_Throws(string setting, string value)
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A")),
            settings: new() { [$"Hailstorm:Scenarios:Test:{setting}"] = value }));
    }

    #endregion

    #region Requests

    [Fact]
    public async Task RunAsync_HttpRequests_AreCountedForEachScenario()
    {
        // fails without using the network. a failed request is counted too
        using var handler = new SocketsHttpHandler { ConnectCallback = (_, _) => throw new IOException("offline") };
        using var client = new HttpClient(handler);

        var step = new DelegateStep("One", context => Assert.ThrowsAsync<HttpRequestException>(
            () => client.GetAsync(new Uri("http://localhost"), context.CancellationToken)));

        var report = await RunAsync(
            services => services
                .AddTestScenario("First", step, step)
                .AddTestScenario("Second", step)
                .AddTestScenario("None", new DelegateStep("One")),
            new()
            {
                ["Hailstorm:Scenarios:First:Iterations"] = "50",
                ["Hailstorm:Scenarios:First:Concurrency"] = "5",
            });

        Assert.Equal([100, 1, 0], report.Scenarios.Select(scenario => scenario.Requests));
    }

    #endregion

    #region Step delay

    [Fact]
    public async Task RunAsync_StepDelay_WaitsBetweenStepsWithoutAddingToTimes()
    {
        var report = await RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A"), new DelegateStep("B"), new DelegateStep("C")),
            settings: new() { ["Hailstorm:Scenarios:Test:StepDelay"] = "300" });

        var scenario = Assert.Single(report.Scenarios);
        var iteration = Assert.Single(scenario.Iterations);

        // two waits for three steps. the limits leave room for the precision of the timer and for a slow computer
        Assert.InRange(scenario.Duration.TotalMilliseconds, 550, double.MaxValue);
        Assert.InRange(iteration.Duration.TotalMilliseconds, 0, 300);
        Assert.Equal(iteration.Steps.Sum(step => step.Duration.Ticks), iteration.Duration.Ticks);
    }

    [Theory]
    [InlineData(0, 0, new[] { 0 })]
    [InlineData(0, 1, new[] { 0, 1 })]
    [InlineData(10, 2, new[] { 10, 11, 12 })]
    public void NextDelay_Jitter_IncludesBothLimits(int delay, int jitter, int[] expected)
    {
        var run = CreateRun(delay, jitter);

        var delays = Enumerable.Range(0, 1000).Select(_ => (int)run.NextDelay().TotalMilliseconds);

        Assert.Equal(expected, delays.Distinct().Order());
    }

    [Fact]
    public void NextDelay_LargestSettings_IsSupportedByTaskDelay()
    {
        Assert.InRange(CreateRun(int.MaxValue, int.MaxValue).NextDelay().TotalMilliseconds, int.MaxValue, uint.MaxValue - 1d);
    }

    private ScenarioRun CreateRun(int delay, int jitter) => new()
    {
        Name = "Test",
        Iterations = 1,
        Concurrency = 1,
        StepDelay = delay,
        StepJitter = jitter,
        Parameters = new ScenarioParameters(),
        Services = new ServiceCollection().BuildServiceProvider(),
        Reporter = _reporter,
    };

    [Fact]
    public async Task RunAsync_StepJitter_VariesWait()
    {
        var waits = new List<TimeSpan>();

        await RunAsync(
            services => services.AddTestScenario(
                "Test",
                new DelegateStep("A", context => Record(context)),
                new DelegateStep("B", context => Record(context))),
            settings: new()
            {
                ["Hailstorm:Scenarios:Test:Iterations"] = "8",
                ["Hailstorm:Scenarios:Test:StepJitter"] = "200",
            });

        // eight waits from 0 to 200 ms are practically never within 20 ms of each other
        Assert.InRange((waits.Max() - waits.Min()).TotalMilliseconds, 20, double.MaxValue);

        Task Record(ScenarioContext<TestState> context)
        {
            var now = TimeSpan.FromMilliseconds(Environment.TickCount64);

            if (context.Step == "A")
                waits.Add(now);
            else
                waits[^1] = now - waits[^1];

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task RunAsync_RunStoppedDuringStepDelay_EndsWaitAndReturnsReport()
    {
        using var cancellation = new CancellationTokenSource();
        var neverStarted = new DelegateStep("B");

        var run = RunAsync(
            services => services.AddTestScenario(
                "Test",
                new DelegateStep("A", _ =>
                {
                    cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
                    return Task.CompletedTask;
                }),
                neverStarted),
            settings: new() { ["Hailstorm:Scenarios:Test:StepDelay"] = "600000" },
            cancellationToken: cancellation.Token);

        var report = await run.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.True(report.IsStopped);
        Assert.Equal(Outcome.Canceled, Assert.Single(Assert.Single(report.Scenarios).Iterations).Outcome);
        Assert.Empty(neverStarted.Contexts);
    }

    #endregion

    #region Context

    [Fact]
    public async Task RunAsync_Parameters_ScenarioOverridesGlobal()
    {
        var step = new DelegateStep("A");

        await RunAsync(
            services => services.AddTestScenario("Test", step),
            settings: new()
            {
                ["Hailstorm:Parameters:Shared"] = "global",
                ["Hailstorm:Parameters:Amount"] = "1",
                ["Hailstorm:Scenarios:test:Parameters:amount"] = "2.5",
            });

        var parameters = Assert.Single(step.Contexts).Parameters;

        Assert.Equal("global", parameters.GetRequired("Shared"));
        Assert.Equal(2.5m, parameters.Get<decimal>("Amount"));
    }

    [Fact]
    public async Task RunAsync_Services_AreScopedToIteration()
    {
        var step = new DelegateStep("A", context =>
        {
            Assert.Same(context.Services.GetRequiredService<TestState>(), context.Services.GetRequiredService<TestState>());
            return Task.CompletedTask;
        });

        var scoped = new List<TestState>();

        await RunAsync(
            services => services
                .AddScoped(_ =>
                {
                    var state = new TestState();
                    scoped.Add(state);
                    return state;
                })
                .AddTestScenario("Test", step),
            settings: new() { ["Hailstorm:Scenarios:Test:Iterations"] = "2" });

        Assert.Equal(2, scoped.Count);
    }

    #endregion

    #region Address

    [Fact]
    public async Task RunAsync_NodeSelected_UsesNodeAddress()
    {
        var report = await RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A")),
            settings: new()
            {
                ["Hailstorm:Environment"] = "Testing",
                ["Hailstorm:Host"] = "https://host.example.com",
                ["Hailstorm:Nodes:Primary"] = "https://primary.example.com",
                ["Hailstorm:Node"] = "primary",
            });

        Assert.Equal("Testing", report.Environment);
        Assert.Equal(new Uri("https://primary.example.com"), report.Address);
    }

    [Fact]
    public async Task RunAsync_UnknownNode_Throws()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(
            services => services.AddTestScenario("Test", new DelegateStep("A")),
            settings: new() { ["Hailstorm:Node"] = "Missing" }));
    }

    [Theory]
    [InlineData("https://api.example.com", "https://api.example.com/products")]
    [InlineData("https://api.example.com/v1", "https://api.example.com/v1/products")]
    [InlineData("https://api.example.com/v1/", "https://api.example.com/v1/products")]
    [InlineData("http://localhost:5080/a%20b/v1", "http://localhost:5080/a%20b/v1/products")]
    public void GetAddress_RelativePath_IsAddedToAddress(string address, string expected)
    {
        var host = new HailstormOptions { Host = new Uri(address) };
        var node = new HailstormOptions { Node = "A", Nodes = { ["A"] = new Uri(address) } };

        Assert.Equal(expected, new Uri(host.GetAddress()!, "products").AbsoluteUri);
        Assert.Equal(expected, new Uri(node.GetAddress()!, "products").AbsoluteUri);
    }

    [Theory]
    [InlineData("localhost:5080")]
    [InlineData("api.example.com")]
    [InlineData("file:///path")]
    public void GetAddress_NotHttp_Throws(string address)
    {
        var uri = new Uri(address, UriKind.RelativeOrAbsolute);

        var host = Assert.Throws<InvalidOperationException>(() => new HailstormOptions { Host = uri }.GetAddress());
        var node = Assert.Throws<InvalidOperationException>(() => new HailstormOptions { Node = "A", Nodes = { ["A"] = uri } }.GetAddress());

        Assert.Contains("The host", host.Message);
        Assert.Contains("Node 'A'", node.Message);
    }

    [Fact]
    public void GetAddress_NotConfigured_ReturnsNull()
    {
        Assert.Null(new HailstormOptions().GetAddress());
    }

    #endregion

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)))
            Interlocked.CompareExchange(ref target, value, current);
    }
}
