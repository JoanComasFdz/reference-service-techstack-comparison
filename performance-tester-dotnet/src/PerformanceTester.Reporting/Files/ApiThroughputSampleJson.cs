using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// API throughput sample for JSON serialization.
/// Uses API-specific naming (calls instead of events).
/// </summary>
internal sealed record ApiThroughputSampleJson
{
    public required DateTime Timestamp { get; init; }
    public required double ElapsedSeconds { get; init; }
    public required int TotalCalls { get; init; }
    public required double CallsPerSecond { get; init; }
}
