using System.Collections.Immutable;
using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Summary;

/// <summary>
/// Turns the measurements k6 wrote during a run into the run's result: request counts, response times (average, 95th
/// and 99th percentile), throughput, and a throughput sample each time k6 counted its virtual users.
/// </summary>
/// <remarks>
/// <para>
/// Throughput and response times count the successful requests only (goodput): a failed request, such as a 500 or
/// a 404, is the cheapest answer a server can give, and counting it made a failing service look the fastest. Failed
/// requests are counted apart, in <see cref="ApiLoadTestResult.FailedRequests"/>.
/// </para>
/// <para>
/// Duration and throughput run from the first request to the last, by the times k6 gave them: k6's start-up and
/// shutdown, which take about the same time for every service, are left out. The requests are counted by their time
/// too, not by where k6 wrote them in its output.
/// </para>
/// </remarks>
internal static class LoadTestSummary
{
    /// <summary>
    /// The result of a run that started at <paramref name="startedAt"/> and took <paramref name="wallDuration"/>
    /// from starting k6 to its exit. Values are rounded to two decimals; with no successful requests, throughput and
    /// response times are zero.
    /// </summary>
    public static ApiLoadTestResult Summarize(
        IReadOnlyList<K6Point> points,
        DateTimeOffset startedAt,
        TimeSpan wallDuration,
        ApiLoadTestOutcome outcome)
    {
        var responseTimes = points
            .OfType<K6Point.RequestTimed>()
            .Where(timed => timed.Succeeded)
            .Select(timed => timed.Milliseconds)
            .Order()
            .ToList();
        var made = points.OfType<K6Point.RequestMade>().ToList();
        var requestTimes = made.Select(request => request.Time.ToUniversalTime()).Order().ToList();
        var successTimes = made.Where(request => request.Succeeded).Select(request => request.Time.ToUniversalTime()).Order().ToImmutableArray();
        var totalRequests = requestTimes.Count;
        var failedRequests = totalRequests - successTimes.Length;
        var average = responseTimes.Count > 0 ? responseTimes.Average() : 0;
        var duration = MeasureRequestSpan(requestTimes, wallDuration);
        var requestsPerSecond = CalculateOverallRate(successTimes, duration);
        // Counts of what k6 reported, and rounded rates and times built from them, can't be negative. A response
        // time k6 reported negative would be a bug in k6.
        var requests = RequestCount.Parse(totalRequests).OrThrow();
        var failed = RequestCount.Parse(failedRequests).OrThrow();
        var roundedAverage = Math.Round(average, 2);
        var averageMs = ResponseTimeMs.Parse(roundedAverage).OrThrow();
        var p95Ms = CalculatePercentile(responseTimes, 0.95);
        var p99Ms = CalculatePercentile(responseTimes, 0.99);
        var p95Margin = CalculatePercentileMargin(responseTimes, 0.95);
        var p99Margin = CalculatePercentileMargin(responseTimes, 0.99);
        var roundedRate = Math.Round(requestsPerSecond, 2);
        var roundedRequestsPerSecond = RequestsPerSecond.Parse(roundedRate).OrThrow();
        var samples = BuildThroughputSamples(points, successTimes, startedAt);
        return new ApiLoadTestResult(
            TotalRequests: requests,
            TotalDuration: duration,
            FailedRequests: failed,
            AverageRequestDurationMs: averageMs,
            P95RequestDurationMs: p95Ms,
            P99RequestDurationMs: p99Ms,
            RequestsPerSecond: roundedRequestsPerSecond,
            ThroughputSamples: samples,
            Outcome: outcome)
        {
            P95MarginMs = p95Margin,
            P99MarginMs = p99Margin,
        };
    }

    /// <summary>
    /// From the first request to the last; with fewer than two requests there is no such time, and it is
    /// <paramref name="wallDuration"/>.
    /// </summary>
    private static TimeSpan MeasureRequestSpan(IReadOnlyList<DateTimeOffset> requestTimes, TimeSpan wallDuration)
    {
        return requestTimes.Count >= 2 ? requestTimes[^1] - requestTimes[0] : wallDuration;
    }

    /// <summary>
    /// The successful requests after the first over the time from the first request to the last: k6 times a request
    /// when it ends, so the first one ended as that time started. With fewer than two successful requests there is no
    /// rate: zero.
    /// </summary>
    private static double CalculateOverallRate(IReadOnlyList<DateTimeOffset> successTimes, TimeSpan duration)
    {
        return successTimes.Count >= 2 && duration > TimeSpan.Zero ? (successTimes.Count - 1) / duration.TotalSeconds : 0;
    }

    /// <summary>
    /// The nearest-rank percentile of <paramref name="sorted"/>, rounded to two decimals; zero when it is empty.
    /// </summary>
    private static ResponseTimeMs CalculatePercentile(IReadOnlyList<double> sorted, double percentile)
    {
        if (sorted.Count == 0)
        {
            return ResponseTimeMs.Zero;
        }

        var rank = (int)Math.Ceiling(sorted.Count * percentile) - 1;
        var index = Math.Clamp(rank, 0, sorted.Count - 1);
        // One of the response times k6 reported, which can't be negative.
        var rounded = Math.Round(sorted[index], 2);
        return ResponseTimeMs.Parse(rounded).OrThrow();
    }

    /// <summary>
    /// How far the nearest-rank <paramref name="percentile"/> of <paramref name="sorted"/> could be off: the larger of
    /// its distances to the ends of its distribution-free 95 % interval, the order statistics whose ranks are
    /// n·p ∓ 1.96·√(n·p·(1 − p)) (the normal approximation of the binomial count of times below the true percentile).
    /// Rounded up to two decimals, and at least 0.01 ms: the times are kept to two decimals, so two percentiles one step
    /// apart can't be told apart. None when an end of the interval falls outside the times: too few requests (at the
    /// 99th percentile, fewer than about 400) to bound the slowest ones.
    /// </summary>
    /// <remarks>
    /// It takes the requests as independent, as <c>MeanMargin</c> does after its correction: it covers the noise
    /// inside one run, not what changes from one run to the next.
    /// </remarks>
    private static Option<ResponseTimeMs> CalculatePercentileMargin(IReadOnlyList<double> sorted, double percentile)
    {
        var count = sorted.Count;
        var expected = count * percentile;
        var spread = 1.96 * Math.Sqrt(expected * (1 - percentile));
        var lowerRank = (int)Math.Floor(expected - spread);
        var upperRank = (int)Math.Ceiling(expected + spread);
        if (lowerRank < 1 || upperRank > count)
        {
            return new Option<ResponseTimeMs>.None();
        }

        var rank = (int)Math.Ceiling(expected) - 1;
        var index = Math.Clamp(rank, 0, count - 1);
        var value = sorted[index];
        var below = value - sorted[lowerRank - 1];
        var above = sorted[upperRank - 1] - value;
        var widest = Math.Max(below, above);
        var roundedUp = Math.Ceiling(widest * 100) / 100;
        var margin = Math.Max(roundedUp, 0.01);
        // Distances between sorted times, so not negative.
        var marginMs = ResponseTimeMs.Parse(margin).OrThrow();
        return new Option<ResponseTimeMs>.Some(marginMs);
    }

    /// <summary>
    /// One sample per <c>vus</c> point, oldest first, with the successful requests k6 timed at or before it. Its rate
    /// counts those requests since the previous sample over the time between them; the first sample's since the first
    /// of them (since <paramref name="startedAt"/> when there was none), not counting that request, as for the whole
    /// run.
    /// </summary>
    private static IReadOnlyList<ApiThroughputSample> BuildThroughputSamples(
        IReadOnlyList<K6Point> points,
        ImmutableArray<DateTimeOffset> sortedRequestTimes,
        DateTimeOffset startedAt)
    {
        var snapshots = points
            .OfType<K6Point.VirtualUsersSampled>()
            .Select(sampled => ToThroughputSample(sampled, sortedRequestTimes))
            .OrderBy(sample => sample.Timestamp)
            .ToList();
        var first = sortedRequestTimes.Length > 0 ? (sortedRequestTimes[0], 1) : (startedAt, 0);
        var previous = snapshots.Select(sample => (sample.Timestamp, sample.CumulativeRequestCount.Value)).Prepend(first);
        return snapshots.Zip(previous, WithRate).ToList();
    }

    /// <summary>The sample without its rate: the successful requests timed at or before it.</summary>
    private static ApiThroughputSample ToThroughputSample(K6Point.VirtualUsersSampled sampled, ImmutableArray<DateTimeOffset> sortedRequestTimes)
    {
        var at = sampled.Time.ToUniversalTime();
        // A count of list entries and k6's count of running virtual users can't be negative.
        var count = CountAtOrBefore(sortedRequestTimes, at);
        var requests = RequestCount.Parse(count).OrThrow();
        var virtualUsers = ActiveVirtualUsers.Parse(sampled.Count).OrThrow();
        return new ApiThroughputSample(at, RequestsPerSecond.Zero, requests, virtualUsers);
    }

    /// <summary>Orders a time at or before the searched one first, and never answers "equal".</summary>
    private static readonly Comparer<DateTimeOffset> AtOrBeforeFirst =
        Comparer<DateTimeOffset>.Create((element, searched) => element <= searched ? -1 : 1);

    /// <summary>
    /// How many of <paramref name="sorted"/> are at or before <paramref name="time"/>, by binary search. The comparer
    /// never answers "equal", so the search never stops on one of several equal times: it ends past the last of them,
    /// and the complement of its result is that position.
    /// </summary>
    private static int CountAtOrBefore(ImmutableArray<DateTimeOffset> sorted, DateTimeOffset time)
    {
        var position = ImmutableArray.BinarySearch(sorted, time, AtOrBeforeFirst);
        return ~position;
    }

    private static ApiThroughputSample WithRate(ApiThroughputSample sample, (DateTimeOffset Time, int Requests) previous)
    {
        var seconds = (sample.Timestamp - previous.Time).TotalSeconds;
        var requests = sample.CumulativeRequestCount.Value - previous.Requests;
        var rate = seconds > 0 ? requests / seconds : 0;
        // Samples are sorted by time and the counts only grow, so the rate can't be negative.
        var roundedRate = Math.Round(rate, 2);
        var rounded = RequestsPerSecond.Parse(roundedRate).OrThrow();
        return sample with { RequestsPerSecond = rounded };
    }
}
