using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// API throughput report for JSON serialization.
/// </summary>
internal sealed record ApiThroughputReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required int SamplingIntervalMs { get; init; }

    public required IReadOnlyList<ApiThroughputSampleJson> Samples { get; init; }

    public required ApiThroughputSummaryJson Summary { get; init; }
}
