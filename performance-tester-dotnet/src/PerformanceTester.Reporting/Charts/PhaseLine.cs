using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// A dotted vertical line where a phase starts or ends, drawn on every panel.
/// </summary>
internal sealed record PhaseLine(double Time, Color Color);
