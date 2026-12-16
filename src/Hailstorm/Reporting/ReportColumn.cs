using Hailstorm.Results;

namespace Hailstorm.Reporting;

/// <summary>
/// A column in the results table.
/// </summary>
/// <param name="Header">The text at the top of the column.</param>
/// <param name="GetValue">Gets the formatted value for a row.</param>
internal sealed record ReportColumn(
    string Header,
    Func<ResultSummary, string> GetValue
);
