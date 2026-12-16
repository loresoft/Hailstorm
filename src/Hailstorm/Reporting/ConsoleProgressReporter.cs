using Spectre.Console;

namespace Hailstorm.Reporting;

/// <summary>
/// Shows a progress bar for each scenario, or no progress when <paramref name="progress"/> is not specified.
/// </summary>
/// <param name="console">The console to write lines to.</param>
/// <param name="progress">The progress display to add the bars to.</param>
internal sealed class ConsoleProgressReporter(IAnsiConsole console, ProgressContext? progress = null) : IProgressReporter
{
    private ProgressTask? _task;

    /// <inheritdoc />
    public void ScenarioStarted(string scenario, int iterations)
        => _task = progress?.AddTask(Markup.Escape(scenario), maxValue: iterations);

    /// <inheritdoc />
    public void IterationCompleted()
        => _task?.Increment(1);

    /// <inheritdoc />
    public void WriteLine(string message)
        => console.WriteLine(message);
}
