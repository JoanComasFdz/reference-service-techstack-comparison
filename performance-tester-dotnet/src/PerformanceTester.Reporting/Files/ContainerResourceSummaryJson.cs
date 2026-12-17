using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Container resource summary for JSON serialization (RabbitMQ, PostgreSQL).
/// Uses generic memory_mb naming.
/// </summary>
internal sealed record ContainerResourceSummaryJson
{
    public required double AvgCpuPercent { get; init; }
    public required double PeakCpuPercent { get; init; }
    public required double AvgMemoryMb { get; init; }
    public required double PeakMemoryMb { get; init; }
    public required int TotalSamples { get; init; }
}
