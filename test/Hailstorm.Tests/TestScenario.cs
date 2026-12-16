using System.Collections.Concurrent;

using Hailstorm.Reporting;

using Microsoft.Extensions.DependencyInjection;

namespace Hailstorm.Tests;

/// <summary>
/// State that records the steps executed in one iteration.
/// </summary>
public sealed class TestState
{
    public List<string> Executed { get; } = [];
}

public sealed class TestScenario : Scenario<TestState>;

/// <summary>
/// A step that runs a delegate and records the context it was called with.
/// </summary>
public sealed class DelegateStep(string name, Func<ScenarioContext<TestState>, Task>? execute = null, int order = 0) : ISequenceStep<TestState>
{
    public string Name => name;

    public int Order => order;

    public ConcurrentQueue<ScenarioContext<TestState>> Contexts { get; } = [];

    public async Task ExecuteAsync(ScenarioContext<TestState> context)
    {
        Contexts.Enqueue(context);
        context.State.Executed.Add(context.Step);

        if (execute is not null)
            await execute(context);
    }
}

public sealed class TestReporter : IProgressReporter
{
    private int _completed;

    public int Completed => _completed;

    public ConcurrentQueue<(string Scenario, int Iterations)> Started { get; } = [];

    public void ScenarioStarted(string scenario, int iterations) => Started.Enqueue((scenario, iterations));

    public void IterationCompleted() => Interlocked.Increment(ref _completed);

    public void WriteLine(string message) { }
}

public static class TestExtensions
{
    public static IServiceCollection AddTestScenario(this IServiceCollection services, string name, params DelegateStep[] steps)
    {
        services.AddKeyedTransient<IScenario, TestScenario>(name);

        foreach (var step in steps)
            services.AddKeyedSingleton<ISequenceStep<TestState>>(name, step);

        return services;
    }
}
