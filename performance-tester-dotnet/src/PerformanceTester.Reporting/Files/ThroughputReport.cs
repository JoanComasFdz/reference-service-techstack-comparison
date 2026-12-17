using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Throughput metrics report with samples and statistical summary.
/// Matches Python throughput report JSON format.
/// </summary>
internal sealed record ThroughputReport
{
    /// <summary>
    /// Test date/time.
    /// </summary>
    public required DateTime TestDate { get; init; }

    /// <summary>
    /// Sampling interval in milliseconds.
    /// </summary>
    public required int SamplingIntervalMs { get; init; }

    /// <summary>
    /// Individual throughput samples (time-series data).
    /// </summary>
    public required IReadOnlyList<ThroughputSampleJson> Samples { get; init; }

    /// <summary>
    /// Statistical summary of throughput data (generic/normalized names).
    /// Nullable because CompareCommand doesn't need summaries (it computes its own from samples).
    /// </summary>
    public ThroughputSummary? Summary { get; init; }
}
