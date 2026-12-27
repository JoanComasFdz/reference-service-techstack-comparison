using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// An API load test's results: phase 3 (the read test, <c>GET /kpi</c>) or phase 4 (the write test,
/// <c>POST /instrument-status</c>).
/// </summary>
public sealed record ApiResults
{
    /// <summary>
    /// API test duration in seconds.
    /// </summary>
    public required double DurationSeconds { get; init; }

    /// <summary>
    /// Total API requests made, failed ones included.
    /// </summary>
    public required int TotalRequests { get; init; }

    /// <summary>
    /// Average API throughput of the successful requests (goodput, requests/second). Reports written before it was
    /// goodput counted every request.
    /// </summary>
    public required double ThroughputCallsPerSec { get; init; }

    /// <summary>
    /// Successful API requests count.
    /// </summary>
    public required int SuccessCount { get; init; }

    /// <summary>
    /// Success percentage (0-100).
    /// </summary>
    public required double SuccessPercentage { get; init; }

    /// <summary>
    /// Failed API requests count.
    /// </summary>
    public required int ErrorCount { get; init; }

    /// <summary>
    /// Error percentage (0-100).
    /// </summary>
    public required double ErrorPercentage { get; init; }

    /// <summary>
    /// Average response time of the successful requests in milliseconds, as k6 measured it. Null in a report written before it was recorded.
    /// </summary>
    public double? AvgResponseTimeMs { get; init; }

    /// <summary>
    /// 95th percentile response time of the successful requests in milliseconds. Null in a report written before it was recorded.
    /// </summary>
    public double? P95ResponseTimeMs { get; init; }

    /// <summary>
    /// 99th percentile response time of the successful requests in milliseconds. Null in a report written before it was recorded.
    /// </summary>
    public double? P99ResponseTimeMs { get; init; }

    /// <summary>
    /// How far <see cref="P95ResponseTimeMs"/> could be off from the run's own requests: the larger distance from it
    /// to an end of the distribution-free 95 % interval of the percentile, in milliseconds, at least 0.01. Null when there were too few
    /// requests to bound it, and in a report written before it was recorded.
    /// </summary>
    public double? P95MarginMs { get; init; }

    /// <summary>The same for <see cref="P99ResponseTimeMs"/>.</summary>
    public double? P99MarginMs { get; init; }

    /// <summary>
    /// True if API load test was aborted early due to consecutive failures.
    /// </summary>
    public bool WasAborted { get; init; } = false;

    /// <summary>
    /// Reason for abort, if test was aborted.
    /// </summary>
    public string? AbortReason { get; init; }

    /// <summary>
    /// Write API test only: the rows the service's database held when the test ended. It started empty, so every
    /// successful write should be one row. Null for the read API test, and in a report written before it was recorded.
    /// </summary>
    public int? RowsStored { get; init; }

    /// <summary>
    /// The CPU time the service's process used from the start of the API test to its end, in seconds (all cores
    /// together), read from the operating system at both ends. Null in a report written before it was recorded.
    /// </summary>
    public double? CpuSeconds { get; init; }

    /// <summary>
    /// The lines of k6's output that couldn't be read: their measurements, perhaps requests, are missing from these
    /// results. 0 when every line was read; null in a report written before it was recorded.
    /// </summary>
    public int? UnreadableK6Lines { get; init; }
}
