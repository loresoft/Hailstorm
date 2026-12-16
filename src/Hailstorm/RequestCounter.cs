using System.Diagnostics.Metrics;

namespace Hailstorm;

/// <summary>
/// Counts the HTTP requests of the process, from the metric that .NET records for each <see cref="HttpClient"/> request.
/// </summary>
/// <remarks>
/// Requests are counted from the time the counter is created until it is disposed.
/// </remarks>
internal sealed class RequestCounter : IDisposable
{
    private readonly MeterListener _listener = new();
    private long _count;

    /// <summary>
    /// Starts counting.
    /// </summary>
    public RequestCounter()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            // recorded once for each request, including the ones without a response
            if (instrument is { Name: "http.client.request.duration", Meter.Name: "System.Net.Http" })
                listener.EnableMeasurementEvents(instrument);
        };

        _listener.SetMeasurementEventCallback<double>((_, _, _, _) => Interlocked.Increment(ref _count));
        _listener.Start();
    }

    /// <summary>
    /// The number of requests that ended.
    /// </summary>
    public long Count => Interlocked.Read(ref _count);

    /// <inheritdoc />
    public void Dispose() => _listener.Dispose();
}
