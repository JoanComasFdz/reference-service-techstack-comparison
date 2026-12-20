using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting.Summary;

/// <summary>
/// Turns the measurements k6 wrote during a run into the run's result: request counts, response times (average, 95th
/// and 99th percentile), throughput, and a throughput sample each time k6 counted its virtual users.
/// </summary>
/// <remarks>
/// Duration and throughput run from the first request to the last, by the times k6 gave them: k6's start-up and
/// shutdown, which take about the same time for every service, are left out. The requests are counted by their time
/// too, not by where k6 wrote them in its output.
/// </remarks>
internal static class LoadTestSummary
{
    /// <summary>
    /// The result of a run that started at <paramref name="startedAt"/> and took <paramref name="wallDuration"/>
    /// from starting k6 to its exit. Values are rounded to two decimals; with no requests they are zero.
    /// </summary>
    public static ApiLoadTestResult Summarize(
        IReadOnlyList<K6Point> points,
        DateTimeOffset startedAt,
        TimeSpan wallDuration,
        ApiLoadTestOutcome outcome)
    {
        var responseTimes = points.OfType<K6Point.RequestTimed>().Select(timed => timed.Milliseconds).Order().ToList();
        var requestTimes = points.OfType<K6Point.RequestMade>().Select(made => made.Time.ToUniversalTime()).Order().ToList();
        var totalRequests = requestTimes.Count;
        var failedRequests = points.OfType<K6Point.RequestChecked>().Count(check => check.Failed);
        var average = responseTimes.Count > 0 ? responseTimes.Average() : 0;
        var duration = LoadDuration(requestTimes, wallDuration);
        var requestsPerSecond = RequestsPerSecond(requestTimes, duration);
        var averageMs = Math.Round(average, 2);
        var p95Ms = Percentile(responseTimes, 0.95);
        var p99Ms = Percentile(responseTimes, 0.99);
        var roundedRequestsPerSecond = Math.Round(requestsPerSecond, 2);
        var samples = ThroughputSamples(points, requestTimes, startedAt);
        return new ApiLoadTestResult(
            TotalRequests: totalRequests,
            TotalDuration: duration,
            FailedRequests: failedRequests,
            AverageRequestDurationMs: averageMs,
            P95RequestDurationMs: p95Ms,
            P99RequestDurationMs: p99Ms,
            RequestsPerSecond: roundedRequestsPerSecond,
            ThroughputSamples: samples,
            Outcome: outcome);
    }

    /// <summary>
    /// From the first request to the last; with fewer than two requests there is no such time, and it is
    /// <paramref name="wallDuration"/>.
    /// </summary>
    private static TimeSpan LoadDuration(IReadOnlyList<DateTimeOffset> requestTimes, TimeSpan wallDuration) =>
        requestTimes.Count >= 2 ? requestTimes[^1] - requestTimes[0] : wallDuration;

    /// <summary>
    /// The requests after the first over the time from the first to the last: k6 times a request when it ends, so the
    /// first one ended as that time started. With fewer than two requests there is no rate: zero.
    /// </summary>
    private static double RequestsPerSecond(IReadOnlyList<DateTimeOffset> requestTimes, TimeSpan duration) =>
        requestTimes.Count >= 2 && duration > TimeSpan.Zero ? (requestTimes.Count - 1) / duration.TotalSeconds : 0;

    /// <summary>
    /// The nearest-rank percentile of <paramref name="sorted"/>, rounded to two decimals; zero when it is empty.
    /// </summary>
    private static double Percentile(IReadOnlyList<double> sorted, double percentile)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }

        var rank = (int)Math.Ceiling(sorted.Count * percentile) - 1;
        var index = Math.Clamp(rank, 0, sorted.Count - 1);
        return Math.Round(sorted[index], 2);
    }

    /// <summary>
    /// One sample per <c>vus</c> point, oldest first, with the requests k6 timed at or before it. Its rate counts the
    /// requests since the previous sample over the time between them; the first sample's since the first request (since
    /// <paramref name="startedAt"/> when there was none), not counting that request, as for the whole run.
    /// </summary>
    private static IReadOnlyList<ApiThroughputSample> ThroughputSamples(
        IReadOnlyList<K6Point> points,
        IReadOnlyList<DateTimeOffset> sortedRequestTimes,
        DateTimeOffset startedAt)
    {
        var snapshots = points
            .OfType<K6Point.VirtualUsersSampled>()
            .Select(sampled => Snapshot(sampled, sortedRequestTimes))
            .OrderBy(sample => sample.Timestamp)
            .ToList();
        var first = sortedRequestTimes.Count > 0 ? (sortedRequestTimes[0], 1) : (startedAt, 0);
        var previous = snapshots.Select(sample => (sample.Timestamp, sample.CumulativeRequestCount)).Prepend(first);
        return snapshots.Zip(previous, WithRate).ToList();
    }

    /// <summary>The sample without its rate: the requests timed at or before it.</summary>
    private static ApiThroughputSample Snapshot(K6Point.VirtualUsersSampled sampled, IReadOnlyList<DateTimeOffset> sortedRequestTimes)
    {
        var at = sampled.Time.ToUniversalTime();
        var requests = CountAtOrBefore(sortedRequestTimes, at);
        return new ApiThroughputSample(at, 0, requests, sampled.Count);
    }

    /// <summary>How many of <paramref name="sorted"/> are at or before <paramref name="time"/>, by binary search.</summary>
    private static int CountAtOrBefore(IReadOnlyList<DateTimeOffset> sorted, DateTimeOffset time)
    {
        var low = 0;
        var high = sorted.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (sorted[middle] <= time)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private static ApiThroughputSample WithRate(ApiThroughputSample sample, (DateTimeOffset Time, int Requests) previous)
    {
        var seconds = (sample.Timestamp - previous.Time).TotalSeconds;
        var requests = sample.CumulativeRequestCount - previous.Requests;
        var rate = seconds > 0 ? requests / seconds : 0;
        var rounded = Math.Round(rate, 2);
        return sample with { RequestsPerSecond = rounded };
    }
}
