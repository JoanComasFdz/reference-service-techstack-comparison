namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// One thing compared runs must share, as text: what it is ("events") and the run's value ("10000").
/// </summary>
internal sealed record Setting(string Name, string Value);
