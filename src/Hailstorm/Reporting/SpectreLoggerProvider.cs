using System.Globalization;

using Microsoft.Extensions.Logging;

using Spectre.Console;
using Spectre.Console.Rendering;

namespace Hailstorm.Reporting;

/// <summary>
/// Writes logs to the same console as the progress bar and the report, so that they do not overwrite each other.
/// </summary>
/// <param name="console">The console to write to.</param>
internal sealed class SpectreLoggerProvider(IAnsiConsole console) : ILoggerProvider
{
    // the last part of the category is enough to recognize the source
    public ILogger CreateLogger(string categoryName) => new SpectreLogger(categoryName[(categoryName.LastIndexOf('.') + 1)..], console);

    /// <inheritdoc />
    public void Dispose()
    {
        // the console is not owned by this provider
    }

    private sealed class SpectreLogger(string name, IAnsiConsole console) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var text = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:HH:mm:ss.fff} [{logLevel}] {name}: {formatter(state, exception)}");

            if (exception is not null)
                text += Environment.NewLine + exception;

            Color color = logLevel switch
            {
                >= LogLevel.Error => Color.Red,
                LogLevel.Warning => Color.Yellow,
                _ => Color.Grey,
            };

            // one write for each entry, so that concurrent iterations do not mix their lines
            console.Write(new LogEntry(text, color));
        }
    }

    /// <summary>
    /// Text that is not wrapped, because output redirected to a file would be wrapped at 80 characters.
    /// </summary>
    private sealed class LogEntry(string text, Color color) : Renderable
    {
        protected override IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
            => [new Segment(text, new Style(color)), Segment.LineBreak];
    }
}
