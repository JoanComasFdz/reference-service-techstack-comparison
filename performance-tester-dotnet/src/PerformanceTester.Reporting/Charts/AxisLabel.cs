using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// An axis's label, in the colour of the series drawn against it.
/// </summary>
internal sealed record AxisLabel(string Text, Color Color);
