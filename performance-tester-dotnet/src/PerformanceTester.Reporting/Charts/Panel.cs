using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// One of the chart's stacked panels: its axes and its series. A resource panel has both axes even without a sample,
/// so the five panels line up.
/// </summary>
internal sealed record Panel(AxisLabel Left, Option<AxisLabel> Right, IReadOnlyList<Series> Series, int Height, bool HasTitle);
