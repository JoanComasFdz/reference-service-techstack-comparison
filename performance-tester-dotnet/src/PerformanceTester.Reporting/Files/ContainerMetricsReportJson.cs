using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Container metrics report for JSON serialization (RabbitMQ, PostgreSQL).
/// </summary>
internal sealed record ContainerMetricsReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required ContainerInfo ContainerInfo { get; init; }

    public required IReadOnlyList<ContainerResourceSample> Samples { get; init; }

    public required ContainerResourceSummaryJson Summary { get; init; }
}
