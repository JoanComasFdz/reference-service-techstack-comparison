using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.Summary;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.Summary;

public sealed class LoadTestSummaryTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly ApiLoadTestOutcome Completed = new ApiLoadTestOutcome.Completed();

    private static IEnumerable<K6Point> Requests(int count, int atMs, double milliseconds = 1, bool failed = false)
    {
        var at = Start.AddMilliseconds(atMs);
        return Enumerable.Range(0, count).SelectMany<int, K6Point>(_ =>
            [
                new K6Point.RequestMade(at, Succeeded: !failed),
                new K6Point.RequestTimed(at, milliseconds, Succeeded: !failed),
            ]);
    }

    private static K6Point Users(int count, int atMs)
    {
        var at = Start.AddMilliseconds(atMs);
        return new K6Point.VirtualUsersSampled(at, count);
    }

    private static ApiThroughputSample Sample(DateTimeOffset at, double rate, int requests, int virtualUsers)
    {
        var requestsPerSecond = RequestsPerSecond.Parse(rate).OrThrow();
        var cumulative = RequestCount.Parse(requests).OrThrow();
        var active = ActiveVirtualUsers.Parse(virtualUsers).OrThrow();
        return new ApiThroughputSample(at, requestsPerSecond, cumulative, active);
    }

    [Fact]
    public void Summarize_ShouldCountRequestsAndFailures()
    {
        List<K6Point> points = [.. Requests(8, atMs: 100), .. Requests(2, atMs: 200, failed: true)];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
        Assert.Equal(10, result.TotalRequests.Value);
        Assert.Equal(2, result.FailedRequests.Value);
        Assert.Equal(Completed, result.Outcome);
    }

    [Fact]
    public void Summarize_ShouldCountOnlySuccessfulRequestsInTheThroughput()
    {
        // 21 requests from 0.5 s to 2.5 s, 10 of them failed: 10 successful requests after the first in those 2 s.
        List<K6Point> points =
        [
            .. Requests(1, atMs: 500),
            .. Requests(5, atMs: 1000, failed: true),
            .. Requests(10, atMs: 1500),
            .. Requests(5, atMs: 2500, failed: true),
        ];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
        Assert.Equal(21, result.TotalRequests.Value);
        Assert.Equal(10, result.FailedRequests.Value);
        Assert.Equal(TimeSpan.FromSeconds(2), result.TotalDuration);
        Assert.Equal(5, result.RequestsPerSecond.Value);
    }

    [Fact]
    public void Summarize_ShouldTakeResponseTimesOfSuccessfulRequestsOnly()
    {
        // The failed requests answered in 0.1 ms, much faster than the 10 ms of the successful ones.
        List<K6Point> points =
        [
            .. Requests(10, atMs: 0, milliseconds: 10),
            .. Requests(90, atMs: 0, milliseconds: 0.1, failed: true),
        ];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        Assert.Equal(10, result.AverageRequestDurationMs.Value);
        Assert.Equal(10, result.P95RequestDurationMs.Value);
        Assert.Equal(10, result.P99RequestDurationMs.Value);
    }

    [Fact]
    public void Summarize_WhenEveryRequestFailed_ShouldHaveNoThroughputAndNoResponseTimes()
    {
        List<K6Point> points = [.. Requests(5, atMs: 500, failed: true), .. Requests(5, atMs: 1500, failed: true), Users(1, atMs: 2000)];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(2), Completed);
        Assert.Equal(10, result.FailedRequests.Value);
        Assert.Equal(0, result.RequestsPerSecond.Value);
        Assert.Equal(0, result.AverageRequestDurationMs.Value);
        Assert.Equal(0, result.P99RequestDurationMs.Value);
        var sample = Assert.Single(result.ThroughputSamples);
        Assert.Equal(0, sample.CumulativeRequestCount.Value);
        Assert.Equal(0, sample.RequestsPerSecond.Value);
    }

    [Fact]
    public void Summarize_ShouldSampleTheThroughputOfSuccessfulRequestsOnly()
    {
        // The first request at 0.5 s; by 1 s 10 more succeeded and 10 failed.
        List<K6Point> points =
        [
            .. Requests(1, atMs: 500),
            .. Requests(10, atMs: 900),
            .. Requests(10, atMs: 900, failed: true),
            Users(2, atMs: 1000),
        ];
        var oneSecondIn = Start.AddSeconds(1);
        List<ApiThroughputSample> expected = [Sample(oneSecondIn, 20, 11, 2)];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        Assert.Equal(expected, result.ThroughputSamples);
    }

    [Fact]
    public void Summarize_ShouldMeasureFromTheFirstRequestToTheLast()
    {
        // k6 ran 4 s, but the requests ended between 0.5 s and 2.5 s: 10 requests after the first in those 2 s.
        List<K6Point> points = [.. Requests(1, atMs: 500), .. Requests(9, atMs: 1500), .. Requests(1, atMs: 2500)];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
        Assert.Equal(TimeSpan.FromSeconds(2), result.TotalDuration);
        Assert.Equal(5, result.RequestsPerSecond.Value);
    }

    [Fact]
    public void Summarize_WhenOneRequest_ShouldTakeTheTimeKSixRanAndNoRate()
    {
        List<K6Point> points = [.. Requests(1, atMs: 500)];
        var wallDuration = TimeSpan.FromSeconds(4);

        var result = LoadTestSummary.Summarize(points, Start, wallDuration, Completed);
        Assert.Equal(1, result.TotalRequests.Value);
        Assert.Equal(wallDuration, result.TotalDuration);
        Assert.Equal(0, result.RequestsPerSecond.Value);
    }

    [Fact]
    public void Summarize_ShouldTakeNearestRankPercentilesOfTheResponseTimes()
    {
        // 1 ms to 100 ms: the 95th percentile is the 95th value, the 99th the 99th.
        var points = Enumerable.Range(1, 100).SelectMany(milliseconds => Requests(1, atMs: 0, milliseconds)).Reverse().ToList();

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        Assert.Equal(50.5, result.AverageRequestDurationMs.Value);
        Assert.Equal(95, result.P95RequestDurationMs.Value);
        Assert.Equal(99, result.P99RequestDurationMs.Value);
    }

    [Fact]
    public void Summarize_ShouldBoundEachPercentileByItsOrderStatistics()
    {
        // 1 ms to 1,000 ms. P95 is the 950th: ranks 950 ∓ 1.96 × √(950 × 0.05) ≈ 950 ∓ 13.5 give the 936th and 964th
        // times, 14 ms either side. P99 is the 990th: 990 ∓ 6.2 give the 983rd and 997th, 7 ms either side.
        var points = Enumerable.Range(1, 1000).SelectMany(milliseconds => Requests(1, atMs: 0, milliseconds)).ToList();

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        var p95Margin = Assert.IsType<ResponseTimeMs>(result.P95MarginMs);
        var p99Margin = Assert.IsType<ResponseTimeMs>(result.P99MarginMs);
        Assert.Equal(14, p95Margin.Value);
        Assert.Equal(7, p99Margin.Value);
    }

    [Fact]
    public void Summarize_WhenTooFewRequestsToBoundThe99thPercentile_ShouldLeaveItsMarginUnknown()
    {
        // 100 requests: the 99th percentile's interval would reach the 101st time. The 95th's runs from the 90th to the
        // 100th, 5 ms either side.
        var points = Enumerable.Range(1, 100).SelectMany(milliseconds => Requests(1, atMs: 0, milliseconds)).ToList();

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        var p95Margin = Assert.IsType<ResponseTimeMs>(result.P95MarginMs);
        Assert.Equal(5, p95Margin.Value);
        Assert.Null(result.P99MarginMs);
    }

    [Fact]
    public void Summarize_WhenEveryRequestTookTheSameTime_ShouldGiveThePercentilesTheTimesResolution()
    {
        // Times are kept to 0.01 ms, so a percentile is never known closer than that.
        var points = Requests(1000, atMs: 0, milliseconds: 0.5).ToList();

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        var p95Margin = Assert.IsType<ResponseTimeMs>(result.P95MarginMs);
        var p99Margin = Assert.IsType<ResponseTimeMs>(result.P99MarginMs);
        Assert.Equal(0.01, p95Margin.Value);
        Assert.Equal(0.01, p99Margin.Value);
    }

    [Fact]
    public void Summarize_WhenFewRequests_ShouldTakeTheSlowestAsTheHighPercentiles()
    {
        List<K6Point> points = [.. Requests(1, atMs: 0, milliseconds: 2.004), .. Requests(1, atMs: 0, milliseconds: 9.876)];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        Assert.Equal(5.94, result.AverageRequestDurationMs.Value);
        Assert.Equal(9.88, result.P95RequestDurationMs.Value);
        Assert.Equal(9.88, result.P99RequestDurationMs.Value);
    }

    [Fact]
    public void Summarize_WhenNoRequests_ShouldBeZero()
    {
        var outcome = new ApiLoadTestOutcome.Aborted("Aborting: 3 consecutive failures detected");

        var result = LoadTestSummary.Summarize([], Start, TimeSpan.Zero, outcome);
        Assert.Equal(0, result.TotalRequests.Value);
        Assert.Equal(0, result.AverageRequestDurationMs.Value);
        Assert.Equal(0, result.P95RequestDurationMs.Value);
        Assert.Equal(0, result.RequestsPerSecond.Value);
        Assert.Empty(result.ThroughputSamples);
        Assert.Equal(outcome, result.Outcome);
    }

    [Fact]
    public void Summarize_ShouldSampleThroughputAtEachVirtualUserCount()
    {
        // The first request at 0.5 s, 10 more by 1 s, 30 in the next second, 5 in the half second after.
        List<K6Point> points =
        [
            .. Requests(1, atMs: 500),
            .. Requests(10, atMs: 900),
            Users(2, atMs: 1000),
            .. Requests(30, atMs: 1500),
            Users(2, atMs: 2000),
            .. Requests(5, atMs: 2200),
            Users(1, atMs: 2500),
        ];
        var oneSecondIn = Start.AddSeconds(1);
        var twoSecondsIn = Start.AddSeconds(2);
        var twoAndAHalfSecondsIn = Start.AddMilliseconds(2500);
        List<ApiThroughputSample> expected =
        [
            Sample(oneSecondIn, 20, 11, 2),
            Sample(twoSecondsIn, 30, 41, 2),
            Sample(twoAndAHalfSecondsIn, 10, 46, 1),
        ];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(3), Completed);
        Assert.Equal(expected, result.ThroughputSamples);
    }

    [Fact]
    public void Summarize_ShouldCountRequestsInASampleByTheirTimeNotTheirPlaceInTheOutput()
    {
        // k6 writes its points in batches: requests timed before a sample can come after it, and the other way round.
        List<K6Point> points =
        [
            .. Requests(1, atMs: 0),
            .. Requests(5, atMs: 1500),
            Users(1, atMs: 1000),
            .. Requests(10, atMs: 500),
            Users(1, atMs: 2000),
        ];
        int[] counts = [11, 16];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(2), Completed);
        var cumulative = result.ThroughputSamples.Select(sample => sample.CumulativeRequestCount.Value);
        Assert.Equal(counts, cumulative);
    }

    [Fact]
    public void Summarize_WhenTwoSamplesShareATime_ShouldGiveTheSecondNoRate()
    {
        List<K6Point> points = [Users(1, atMs: 1000), .. Requests(3, atMs: 1000), Users(1, atMs: 1000)];
        double[] noRates = [0.0, 0.0];

        var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
        var rates = result.ThroughputSamples.Select(sample => sample.RequestsPerSecond.Value);
        Assert.Equal(noRates, rates);
    }
}
