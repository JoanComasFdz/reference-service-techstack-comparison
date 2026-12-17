using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// One line of a panel: its values over time (as OLE Automation dates, ScottPlot's time axis), filled underneath, with a
/// dashed line at its average.
/// </summary>
internal sealed record Series(
    string Legend,
    IReadOnlyList<double> Times,
    IReadOnlyList<double> Values,
    double Average,
    Color Line,
    Color AverageLine,
    double FillAlpha,
    YAxis Axis);
