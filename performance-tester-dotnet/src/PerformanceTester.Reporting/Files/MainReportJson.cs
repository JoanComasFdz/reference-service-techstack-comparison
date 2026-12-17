using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Main report for JSON serialization.
/// Wraps existing model types with a formatted test_date string.
/// </summary>
internal sealed record MainReportJson
{
    [JsonPropertyName("test_date")]
    public required string TestDateFormatted { get; init; }

    public required double TotalRuntimeSeconds { get; init; }

    public required SystemInfo System { get; init; }

    public required PhaseTimestamps PhaseTimestamps { get; init; }

    public required MonitoredProcess MonitoredProcess { get; init; }

    public required TestConfiguration Configuration { get; init; }

    public required TestResults Results { get; init; }
}
