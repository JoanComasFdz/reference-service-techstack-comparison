using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Process-specific resource metrics report (CPU/RSS memory/threads) with samples and statistical summary.
/// </summary>
internal sealed record ProcessResourceMetricsReport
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
    /// Uses ProcessResourceSample directly — no separate JSON DTO needed.
    /// </summary>
    public required IReadOnlyList<ProcessResourceSample> Samples { get; init; }

    /// <summary>
    /// Statistical summary of CPU metrics.
    /// </summary>
    public ResourceSummary? CpuSummary { get; init; }

    /// <summary>
    /// Statistical summary of memory metrics.
    /// </summary>
    public ResourceSummary? MemorySummary { get; init; }
}
