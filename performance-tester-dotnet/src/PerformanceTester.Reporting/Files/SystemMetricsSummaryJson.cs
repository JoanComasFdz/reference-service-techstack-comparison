using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// System-wide metrics summary for JSON serialization.
/// Includes CPU, memory usage, and memory percentage metrics.
/// </summary>
internal sealed record SystemMetricsSummaryJson
{
    public required double AvgCpuPercent { get; init; }
    public required double PeakCpuPercent { get; init; }
    public required double MinCpuPercent { get; init; }
    public required double AvgMemoryUsedMb { get; init; }
    public required double PeakMemoryUsedMb { get; init; }
    public required double AvgMemoryPercent { get; init; }
    public required double PeakMemoryPercent { get; init; }
    public required int TotalSamples { get; init; }
}
