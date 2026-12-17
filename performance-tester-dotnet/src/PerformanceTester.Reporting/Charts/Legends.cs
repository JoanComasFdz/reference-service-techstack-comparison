using System.Globalization;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// The text of a series' legend: its name, then its summary, one value per line, in the invariant culture.
/// </summary>
internal static class Legends
{
    /// <summary>A resource series: average, minimum, maximum and mode, with the unit.</summary>
    public static string Resource(string title, ResourceSummary summary) => string.Create(
        CultureInfo.InvariantCulture,
        $"{title}\n" +
        $"Avg: {summary.Avg:F1} {summary.Unit}\n" +
        $"Min: {summary.Min:F1} {summary.Unit}\n" +
        $"Max: {summary.Max:F1} {summary.Unit}\n" +
        $"Mode: {summary.Mode} {summary.Unit}\n");

    /// <summary>
    /// A throughput series: average (with its response time), minimum, maximum, the average rounded as the mode,
    /// standard deviation and coefficient of variation.
    /// </summary>
    public static string Throughput(string title, ThroughputSummary summary) => string.Create(
        CultureInfo.InvariantCulture,
        $"{title}\n" +
        $"Avg: {summary.AvgRate:F1} ({summary.AvgResponseTimeMs:F2}ms)\n" +
        $"Min: {summary.MinRate:F1}\n" +
        $"Max: {summary.PeakRate:F1}\n" +
        $"Mode: {(int)Math.Round(summary.AvgRate)}\n" +
        $"Std Dev: {summary.StdDevRate:F1}\n" +
        $"CV: {summary.CvRate:F1}%\n");
}
