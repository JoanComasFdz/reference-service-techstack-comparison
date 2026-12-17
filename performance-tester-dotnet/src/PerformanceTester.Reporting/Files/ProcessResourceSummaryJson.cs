using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Process resource summary for JSON serialization.
/// Uses process-specific naming (memory_rss_mb).
/// </summary>
internal sealed record ProcessResourceSummaryJson
{
    public required double AvgCpuPercent { get; init; }
    public required double PeakCpuPercent { get; init; }
    public required double AvgMemoryRssMb { get; init; }
    public required double PeakMemoryRssMb { get; init; }
    public required int TotalSamples { get; init; }
}
