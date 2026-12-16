using Hailstorm.Results;

namespace Hailstorm.Reporting;

/// <summary>
/// Writes the report of a test run. All registered outputs are used.
/// </summary>
public interface IReportOutput
{
    /// <summary>
    /// Writes the report. Also called when the test run was stopped or has failures.
    /// </summary>
    /// <param name="report">The report to write.</param>
    /// <param name="cancellationToken">Cancels writing the report.</param>
    /// <returns>A task that completes when the report is written.</returns>
    Task WriteAsync(RunReport report, CancellationToken cancellationToken = default);
}
