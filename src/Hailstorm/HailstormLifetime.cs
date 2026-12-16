using Microsoft.Extensions.Hosting;

namespace Hailstorm;

/// <summary>
/// Replaces the console lifetime of .NET, which would keep the second Ctrl+C from ending the process.
/// </summary>
internal sealed class HailstormLifetime : IHostLifetime
{
    /// <inheritdoc />
    public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
