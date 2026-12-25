using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// A ranked value that was measured, and how far it could be off: <paramref name="Value"/> ± <paramref name="Margin"/>
/// (the 95 % interval of a run's average, <see cref="ThroughputSummary.Margin"/>). A margin of 0 is a value taken as
/// exact; no margin is unknown (too few samples to estimate it), so the value can't win a place over another. A value
/// that wasn't measured has no estimate.
/// </summary>
internal sealed record Estimate(double Value, Option<double> Margin);
