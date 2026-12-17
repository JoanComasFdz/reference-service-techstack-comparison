using Dunet;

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
    /// A ranked column: each run's <paramref name="Value"/>, written with <paramref name="Text"/>, gets a medal when
    /// it is on the podium <paramref name="Rank"/> picks from the column's values.
    /// </summary>
    partial record Ranked(
        string Header,
        Func<RunMetrics, double> Value,
        Func<double, string> Text,
        Func<IEnumerable<double>, Podium> Rank);
}
