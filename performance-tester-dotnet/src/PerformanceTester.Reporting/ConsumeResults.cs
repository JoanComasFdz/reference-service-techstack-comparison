using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Phase 2 consume results.
/// </summary>
public sealed record ConsumeResults
{
    /// <summary>
    /// Consume duration in seconds.
    /// </summary>
    public required double DurationSeconds { get; init; }

    /// <summary>
    /// Average consume throughput (events/second).
    /// </summary>
    public required double ThroughputEventsPerSec { get; init; }
}
