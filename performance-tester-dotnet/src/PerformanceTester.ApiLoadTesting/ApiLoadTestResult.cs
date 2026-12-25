using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Represents the final result of an API load test.
/// This model is owned by the ApiLoadTesting slice (producer-owned contract).
/// </summary>
/// <param name="TotalRequests">Total HTTP requests sent during test, failed ones included.</param>
/// <param name="TotalDuration">From the first request to the last, by k6's times: k6's start-up and shutdown are left out. With fewer than two requests, from starting k6 to its exit.</param>
/// <param name="FailedRequests">Number of failed HTTP requests: their status wasn't the one the script expects, or they got no answer.</param>
/// <param name="AverageRequestDurationMs">Average duration of the successful requests in milliseconds.</param>
/// <param name="P95RequestDurationMs">95th percentile duration of the successful requests in milliseconds.</param>
/// <param name="P99RequestDurationMs">99th percentile duration of the successful requests in milliseconds.</param>
/// <param name="RequestsPerSecond">Successful requests per second (goodput) over <paramref name="TotalDuration"/>: the successful requests after the first over that time; zero with fewer than two.</param>
/// <param name="ThroughputSamples">Throughput samples captured during test, of the successful requests.</param>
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
    ApiLoadTestOutcome Outcome)
{
    /// <summary>
    /// The lines of k6's output that looked like measurements but couldn't be read: each lost a point, perhaps a
    /// request, so the counts above may be short by as many. Zero in a sound run.
    /// </summary>
    public LineCount UnreadableLines { get; init; } = LineCount.Zero;

    /// <summary>
    /// How far <see cref="P95RequestDurationMs"/> could be off from this run's own requests: the larger distance from it
    /// to an end of the distribution-free 95 % interval of the percentile, from the order statistics of the successful requests' times
    /// (<see cref="Summary.LoadTestSummary"/>), never less than 0.01 ms, the resolution the times are kept with. None
    /// when there are too few requests to bound it.
    /// </summary>
    public Option<ResponseTimeMs> P95MarginMs { get; init; } = new Option<ResponseTimeMs>.None();

    /// <summary>The same for <see cref="P99RequestDurationMs"/>.</summary>
    public Option<ResponseTimeMs> P99MarginMs { get; init; } = new Option<ResponseTimeMs>.None();
}
