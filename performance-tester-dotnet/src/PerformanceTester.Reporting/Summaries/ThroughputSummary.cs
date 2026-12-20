using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// Statistical summary of throughput metrics.
/// Used for internal calculation output and chart data loading.
/// </summary>
internal sealed record ThroughputSummary
{
    /// <summary>
    /// Average throughput rate.
    /// </summary>
    public required double AvgRate { get; init; }

    /// <summary>
    /// Peak (maximum) throughput rate.
    /// </summary>
    public required double PeakRate { get; init; }

    /// <summary>
    /// Minimum throughput rate (zero values excluded).
    /// </summary>
    public required double MinRate { get; init; }

    /// <summary>
    /// Standard deviation of throughput rate.
    /// </summary>
    public required double StdDevRate { get; init; }

    /// <summary>
    /// Coefficient of variation as percentage (0-100+).
    /// </summary>
    public required double CvRate { get; init; }

    /// <summary>
    /// 1000 / <see cref="AvgRate"/>: the mean time per event or call, in milliseconds. Not a measured response time.
    /// </summary>
    public required double AvgResponseTimeMs { get; init; }

    /// <summary>
    /// Total number of samples.
    /// </summary>
    public required int TotalSamples { get; init; }

    /// <summary>
    /// Total cumulative count (sum of all events/calls).
    /// </summary>
    public required int TotalCount { get; init; }
}
