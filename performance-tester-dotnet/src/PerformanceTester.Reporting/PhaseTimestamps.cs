using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Phase timing information (elapsed seconds from test start).
/// </summary>
public sealed record PhaseTimestamps
{
    /// <summary>
    /// Phase 1 (publish) start time: when the event test started, after Setup and Warmup.
    /// </summary>
    public required double Phase1Start { get; init; }

    /// <summary>
    /// Phase 1 (publish) end time.
    /// </summary>
    public required double Phase1End { get; init; }

    /// <summary>
    /// Phase 2 (consume) start time: the same as <see cref="Phase1Start"/>, as publishing and consuming start together.
    /// </summary>
    public required double Phase2Start { get; init; }

    /// <summary>
    /// Phase 2 (consume) end time.
    /// </summary>
    public required double Phase2End { get; init; }

    /// <summary>
    /// Phase 3 (API load test) start time.
    /// </summary>
    public required double Phase3Start { get; init; }

    /// <summary>
    /// Phase 3 (API load test) end time.
    /// </summary>
    public required double Phase3End { get; init; }

    /// <summary>
    /// Phase 4 (write API load test) start time. Null in a report from before the write test existed.
    /// </summary>
    public double? Phase4Start { get; init; }

    /// <summary>
    /// Phase 4 (write API load test) end time. Null in a report from before the write test existed.
    /// </summary>
    public double? Phase4End { get; init; }
}
