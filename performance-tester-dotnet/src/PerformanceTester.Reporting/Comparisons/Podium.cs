namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The best three distinct values of a ranked column, best first. It has fewer places when the column has fewer
/// distinct values.
/// </summary>
internal sealed record Podium(IReadOnlyList<double> Places);
