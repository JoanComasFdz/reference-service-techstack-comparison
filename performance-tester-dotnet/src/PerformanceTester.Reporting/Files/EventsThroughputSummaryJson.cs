using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Events throughput summary for JSON serialization.
/// Property names serialize to events-specific snake_case via SnakeCaseLower policy
/// (e.g., AvgEventsPerSecond → avg_events_per_second).
/// </summary>
internal sealed record EventsThroughputSummaryJson
{
    public required double AvgEventsPerSecond { get; init; }
    public required double PeakEventsPerSecond { get; init; }
    public required double MinEventsPerSecond { get; init; }
    public required double StdDevEventsPerSecond { get; init; }
    public required double CvEventsPerSecond { get; init; }
    public required double AvgResponseTimeMs { get; init; }
    public required int TotalSamples { get; init; }
    public required int TotalEvents { get; init; }
}
