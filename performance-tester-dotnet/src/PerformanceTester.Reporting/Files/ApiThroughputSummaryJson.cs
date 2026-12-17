using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// API throughput summary for JSON serialization.
/// Property names serialize to API-specific snake_case via SnakeCaseLower policy
/// (e.g., AvgCallsPerSecond → avg_calls_per_second).
/// </summary>
internal sealed record ApiThroughputSummaryJson
{
    public required double AvgCallsPerSecond { get; init; }
    public required double PeakCallsPerSecond { get; init; }
    public required double MinCallsPerSecond { get; init; }
    public required double StdDevCallsPerSecond { get; init; }
    public required double CvCallsPerSecond { get; init; }
    public required double AvgResponseTimeMs { get; init; }
    public required int TotalSamples { get; init; }
    public required int TotalCalls { get; init; }
}
