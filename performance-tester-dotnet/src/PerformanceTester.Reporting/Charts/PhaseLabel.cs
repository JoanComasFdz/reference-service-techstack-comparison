using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// A phase's name, written at the top of the throughput panel, halfway through the phase.
/// </summary>
internal sealed record PhaseLabel(string Text, double Time, Color Color);
