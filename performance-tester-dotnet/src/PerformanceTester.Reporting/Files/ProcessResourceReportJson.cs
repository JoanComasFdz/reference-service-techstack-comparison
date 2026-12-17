using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Process resource metrics report for JSON serialization.
/// </summary>
internal sealed record ProcessResourceReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required ProcessInfoJson ProcessInfo { get; init; }

    public required int SamplingIntervalMs { get; init; }

    public required IReadOnlyList<ProcessResourceSample> Samples { get; init; }

    public required ProcessResourceSummaryJson Summary { get; init; }
}
