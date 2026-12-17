using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Resource metrics report (CPU/RAM) with samples and statistical summary.
/// Used for process, container, and system-wide metrics.
/// </summary>
internal sealed record ResourceMetricsReport
{
    /// <summary>
    /// Test date/time.
    /// </summary>
    public required DateTime TestDate { get; init; }

    /// <summary>
    /// Sampling interval in milliseconds.
    /// </summary>
    public required int SamplingIntervalMs { get; init; }

    /// <summary>
    /// Individual resource samples (time-series data).
    /// </summary>
    public required IReadOnlyList<ResourceSampleJson> Samples { get; init; }

    /// <summary>
    /// Statistical summary of CPU metrics.
    /// </summary>
    public required ResourceSummary CpuSummary { get; init; }

    /// <summary>
    /// Statistical summary of memory metrics.
    /// </summary>
    public required ResourceSummary MemorySummary { get; init; }
}
