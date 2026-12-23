using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Test configuration parameters.
/// </summary>
public sealed record ReportConfiguration
{
    /// <summary>
    /// Number of events published and consumed.
    /// </summary>
    public required int NumEvents { get; init; }

    /// <summary>
    /// API load test duration (e.g., "30s", "2m").
    /// </summary>
    public required string ApiDuration { get; init; }

    /// <summary>
    /// Number of concurrent API workers (k6 VUs).
    /// </summary>
    public required int ApiConcurrentWorkers { get; init; }

    /// <summary>
    /// Most events the warmup could publish (<c>--warmup-events</c>). Null in a report from before it was recorded.
    /// </summary>
    public int? WarmupEvents { get; init; }

    /// <summary>
    /// Most calls the warmup could make to each API (<c>--warmup-api-calls</c>). Null in a report from before it was
    /// recorded.
    /// </summary>
    public int? WarmupApiCalls { get; init; }

    /// <summary>
    /// RabbitMQ exchange name for publishing.
    /// </summary>
    public required string RabbitmqExchange { get; init; }

    /// <summary>
    /// RabbitMQ consumer queue name.
    /// </summary>
    public required string ConsumerQueue { get; init; }

    /// <summary>
    /// API endpoint URL tested.
    /// </summary>
    public required string ApiEndpoint { get; init; }

    /// <summary>
    /// Write API endpoint URL tested (<c>POST</c>). Null in a report from before the write test existed.
    /// </summary>
    public string? WriteApiEndpoint { get; init; }

    /// <summary>
    /// Published event type (CloudEvent type field).
    /// </summary>
    public required string PublishEventType { get; init; }

    /// <summary>
    /// Consumed event type (CloudEvent type field).
    /// </summary>
    public required string ConsumeEventType { get; init; }
}
