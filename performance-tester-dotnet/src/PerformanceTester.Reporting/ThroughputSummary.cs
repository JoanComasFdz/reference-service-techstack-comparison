using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// The summary of one throughput series (consumed events, read API calls or write API calls), as the test computed it:
/// the average the test measured, and the peak, minimum and spread of its samples' rates.
/// </summary>
public sealed record ThroughputSummary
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

    /// <summary>
    /// How far <see cref="AvgRate"/> could be off from the run's own samples, in its unit: the half-width of the 95 %
    /// confidence interval of the samples' mean. Null when it can't be estimated (too few samples, or too few
    /// independent ones), and in reports written before margins were stored: the noise is unknown, not zero. Reports
    /// written before unknown margins were stored as null have 0 for both.
    /// </summary>
    public double? Margin { get; init; }

    /// <summary>
    /// How much slower the first 10 % of the samples were than their second half, in percent of the second half:
    /// above about 5 % the service was still warming up during the phase. Null with fewer than 10 samples.
    /// </summary>
    public double? RampPercent { get; init; }
}
