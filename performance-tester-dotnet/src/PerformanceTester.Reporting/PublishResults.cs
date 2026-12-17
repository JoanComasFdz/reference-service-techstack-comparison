using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Phase 1 publish results.
/// </summary>
public sealed record PublishResults
{
    /// <summary>
    /// Publish duration in seconds.
    /// </summary>
    public required double DurationSeconds { get; init; }

    /// <summary>
    /// Average publish throughput (events/second).
    /// </summary>
    public required double ThroughputEventsPerSec { get; init; }
}
