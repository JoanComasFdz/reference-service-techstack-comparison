using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// System metrics report for JSON serialization.
/// </summary>
internal sealed record SystemMetricsReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required int CpuCount { get; init; }

    public required int SamplingIntervalMs { get; init; }

    public required IReadOnlyList<SystemResourceSample> Samples { get; init; }

    public required SystemMetricsSummaryJson Summary { get; init; }

    public required bool IsWsl2 { get; init; }
}
