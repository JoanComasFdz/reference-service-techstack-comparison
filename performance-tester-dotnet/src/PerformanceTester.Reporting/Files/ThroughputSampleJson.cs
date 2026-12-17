using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Individual throughput sample for JSON input/output.
/// Used for chart generation - stores normalized values.
/// </summary>
internal sealed record ThroughputSampleJson
{
    /// <summary>
    /// Sample timestamp (UTC).
    /// </summary>
    public required DateTime Timestamp { get; init; }

    /// <summary>
    /// Elapsed seconds since test start.
    /// </summary>
    public required double ElapsedSeconds { get; init; }

    /// <summary>
    /// Cumulative count (total events or calls) - normalized from source data.
    /// Property order matches Python JSON format (total_events before events_per_second).
    /// </summary>
    public int TotalEvents { get; init; }

    /// <summary>
    /// Throughput rate (events/s or calls/s) - normalized from source data.
    /// </summary>
    public double EventsPerSecond { get; init; }

    /// <summary>
    /// Gets the throughput rate for chart generation.
    /// </summary>
    [JsonIgnore]
    public double ThroughputRate => EventsPerSecond;

    /// <summary>
    /// Gets the cumulative count for chart generation.
    /// </summary>
    [JsonIgnore]
    public int CumulativeCount => TotalEvents;
}
