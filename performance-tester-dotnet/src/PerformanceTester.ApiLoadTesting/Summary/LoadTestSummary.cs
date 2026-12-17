using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting.Summary;

/// <summary>
/// Turns the measurements k6 wrote during a run into the run's result: request counts, response times (average, 95th
/// and 99th percentile), throughput, and a throughput sample each time k6 counted its virtual users.
/// </summary>
internal static class LoadTestSummary
{
    /// <summary>
    /// The result of a run that started at <paramref name="startedAt"/> and lasted <paramref name="duration"/>.
    /// Values are rounded to two decimals; with no requests they are zero.
    /// </summary>
    public static ApiLoadTestResult Summarize(
        IReadOnlyList<K6Point> points,
        DateTimeOffset startedAt,
        TimeSpan duration,
        ApiLoadTestOutcome outcome)
    {
        var responseTimes = points.OfType<K6Point.RequestTimed>().Select(timed => timed.Milliseconds).Order().ToList();
        var totalRequests = points.OfType<K6Point.RequestMade>().Count();
        var failedRequests = points.OfType<K6Point.RequestChecked>().Count(check => check.Failed);
        var average = responseTimes.Count > 0 ? responseTimes.Average() : 0;
        var requestsPerSecond = duration > TimeSpan.Zero ? totalRequests / duration.TotalSeconds : 0;
        var averageMs = Math.Round(average, 2);
        var p95Ms = Percentile(responseTimes, 0.95);
        var p99Ms = Percentile(responseTimes, 0.99);
        var roundedRequestsPerSecond = Math.Round(requestsPerSecond, 2);
        var samples = ThroughputSamples(points, startedAt);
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
    /// One sample per <c>vus</c> point, oldest first, with the requests made before it. Its rate counts the requests
    /// since the previous sample (since the start, for the first) over the time between them.
    /// </summary>
    private static IReadOnlyList<ApiThroughputSample> ThroughputSamples(IReadOnlyList<K6Point> points, DateTimeOffset startedAt)
    {
        var snapshots = Snapshots(points).OrderBy(sample => sample.Timestamp).ToList();
        var previous = snapshots.Select(sample => (sample.Timestamp, sample.CumulativeRequestCount)).Prepend((startedAt, 0));
        return snapshots.Zip(previous, WithRate).ToList();
    }

    /// <summary>The samples without their rates: k6 writes its points in order, so the requests counted so far are the ones made before.</summary>
    private static List<ApiThroughputSample> Snapshots(IReadOnlyList<K6Point> points)
    {
        var requestsSoFar = 0;
        var snapshots = new List<ApiThroughputSample>();
        foreach (var point in points)
        {
            switch (point)
            {
                case K6Point.RequestMade:
                    requestsSoFar++;
                    break;

                case K6Point.VirtualUsersSampled sampled:
                    var at = sampled.Time.ToUniversalTime();
                    var snapshot = new ApiThroughputSample(at, 0, requestsSoFar, sampled.Count);
                    snapshots.Add(snapshot);
                    break;
            }
        }

        return snapshots;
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
