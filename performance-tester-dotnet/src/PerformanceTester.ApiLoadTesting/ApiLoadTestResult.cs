using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Represents the final result of an API load test.
/// This model is owned by the ApiLoadTesting slice (producer-owned contract).
/// </summary>
/// <param name="TotalRequests">Total HTTP requests sent during test.</param>
/// <param name="TotalDuration">From the first request to the last, by k6's times: k6's start-up and shutdown are left out. With fewer than two requests, from starting k6 to its exit.</param>
/// <param name="FailedRequests">Number of failed HTTP requests.</param>
/// <param name="AverageRequestDurationMs">Average request duration in milliseconds.</param>
/// <param name="P95RequestDurationMs">95th percentile request duration in milliseconds.</param>
/// <param name="P99RequestDurationMs">99th percentile request duration in milliseconds.</param>
/// <param name="RequestsPerSecond">Average requests per second (throughput) over <paramref name="TotalDuration"/>: the requests after the first over that time; zero with fewer than two requests.</param>
/// <param name="ThroughputSamples">Collection of throughput samples captured during test.</param>
/// <param name="Outcome">Whether k6 ran for the whole duration, or was aborted after consecutive failures.</param>
public sealed record ApiLoadTestResult(
    RequestCount TotalRequests,
    TimeSpan TotalDuration,
    RequestCount FailedRequests,
    ResponseTimeMs AverageRequestDurationMs,
    ResponseTimeMs P95RequestDurationMs,
    ResponseTimeMs P99RequestDurationMs,
    RequestsPerSecond RequestsPerSecond,
    IReadOnlyCollection<ApiThroughputSample> ThroughputSamples,
    ApiLoadTestOutcome Outcome);
