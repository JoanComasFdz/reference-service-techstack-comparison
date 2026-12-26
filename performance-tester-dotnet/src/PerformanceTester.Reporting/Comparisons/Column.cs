using Dunet;
using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// A column of a comparison table, after the run's number: its header, and how each run's cell is written.
/// </summary>
[Union]
internal partial record Column
{
    /// <summary>A column shown as it is: the run's date, service or configuration.</summary>
    partial record Plain(string Header, Func<RunMetrics, string> Text);

    /// <summary>
    /// A ranked column: each run's <paramref name="Value"/> ± <paramref name="Margin"/>, written with
    /// <paramref name="Text"/>, gets a medal when it is on the podium <paramref name="Rank"/> picks from the column's
    /// values; a run without a value shows N/A and takes no place. A column of counted values (an error percentage) has no margin: <see cref="Tables"/>' <c>TakeNoMargin</c>; a single
    /// sample (a peak or a minimum window) is not ranked at all. The
    /// margin is written in percent of the value, or, with <paramref name="AbsoluteMargin"/>, in the value's unit with
    /// <paramref name="Text"/>: for values that can be near zero, where a percentage means nothing. A run for which
    /// <paramref name="Ranks"/> is false (when given) shows its value marked <c>!</c>, takes no place and gets no medal:
    /// its value is there, but isn't fit to rank (a warmup that wasn't steady).
    /// </summary>
    partial record Ranked(
        string Header,
        Func<RunMetrics, Option<double>> Value,
        Func<RunMetrics, Option<double>> Margin,
        Func<double, string> Text,
        Func<IEnumerable<Estimate>, Podium> Rank,
        bool AbsoluteMargin = false,
        Func<RunMetrics, bool>? Ranks = null);
}
