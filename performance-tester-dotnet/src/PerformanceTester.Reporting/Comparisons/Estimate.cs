namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// A ranked value and how far it could be off: <paramref name="Value"/> ± <paramref name="Margin"/> (the 95 % interval
/// of a run's average, <see cref="ThroughputSummary.Margin"/>). A margin of 0 is a value taken as exact. A NaN value was
/// not measured.
/// </summary>
internal sealed record Estimate(double Value, double Margin);
