using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Aggregated test results for all phases.
/// </summary>
public sealed record TestResults
{
    /// <summary>
    /// What the warmup did before the measured phases. Null in a report from before the warmup was recorded.
    /// </summary>
    public WarmupResults? Phase0Warmup { get; init; }

    /// <summary>
    /// Phase 1 (publish events) results.
    /// </summary>
    public required PublishResults Phase1Publish { get; init; }

    /// <summary>
    /// Phase 2 (consume events) results.
    /// </summary>
    public required ConsumeResults Phase2Consume { get; init; }

    /// <summary>
    /// Phase 3 (API load test) results.
    /// </summary>
    public required ApiResults Phase3Api { get; init; }

    /// <summary>
    /// Phase 4 (write API load test: <c>POST /instrument-status</c>) results. Null in a report from before the write
    /// test existed.
    /// </summary>
    public ApiResults? Phase4WriteApi { get; init; }
}
