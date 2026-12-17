using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Events throughput report for JSON serialization.
/// </summary>
internal sealed record EventsThroughputReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required int SamplingIntervalMs { get; init; }

    public required IReadOnlyList<ThroughputSampleJson> Samples { get; init; }

    public required EventsThroughputSummaryJson Summary { get; init; }
}
