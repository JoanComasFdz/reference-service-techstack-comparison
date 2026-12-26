using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.Summary;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.Summary;

public sealed class LoadTestSummaryTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly ApiLoadTestOutcome Completed = new ApiLoadTestOutcome.Completed();

    private static IEnumerable<K6Point> BuildRequests(int count, int atMs, double milliseconds = 1, bool failed = false)
    {
        var at = Start.AddMilliseconds(atMs);
        return Enumerable.Range(0, count).SelectMany<int, K6Point>(_ =>
            [
                new K6Point.RequestMade(at, Succeeded: !failed),
                new K6Point.RequestTimed(at, milliseconds, Succeeded: !failed),
            ]);
    }

    private static K6Point BuildUsers(int count, int atMs)
    {
        var at = Start.AddMilliseconds(atMs);
        return new K6Point.VirtualUsersSampled(at, count);
    }

    private static ApiThroughputSample BuildSample(DateTimeOffset at, double rate, int requests, int virtualUsers)
    {
        var requestsPerSecond = RequestsPerSecond.Parse(rate).OrThrow();
        var cumulative = RequestCount.Parse(requests).OrThrow();
        var active = ActiveVirtualUsers.Parse(virtualUsers).OrThrow();
        return new ApiThroughputSample(at, requestsPerSecond, cumulative, active);
    }

    public sealed class Summarize
    {
        [Fact]
        public void SomeRequestsFailed_CountsRequestsAndFailures()
        {
            List<K6Point> points = [.. BuildRequests(8, atMs: 100), .. BuildRequests(2, atMs: 200, failed: true)];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
            Assert.Equal(10, result.TotalRequests.Value);
            Assert.Equal(2, result.FailedRequests.Value);
            Assert.Equal(Completed, result.Outcome);
        }

        [Fact]
        public void SomeRequestsFailed_CountsOnlySuccessfulRequestsInTheThroughput()
        {
            // 21 requests from 0.5 s to 2.5 s, 10 of them failed: 10 successful requests after the first in those 2 s.
            List<K6Point> points =
            [
                .. BuildRequests(1, atMs: 500),
                .. BuildRequests(5, atMs: 1000, failed: true),
                .. BuildRequests(10, atMs: 1500),
                .. BuildRequests(5, atMs: 2500, failed: true),
            ];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
            Assert.Equal(21, result.TotalRequests.Value);
            Assert.Equal(10, result.FailedRequests.Value);
            Assert.Equal(TimeSpan.FromSeconds(2), result.TotalDuration);
            Assert.Equal(5, result.RequestsPerSecond.Value);
        }

        [Fact]
        public void SomeRequestsFailed_TakesResponseTimesOfSuccessfulRequestsOnly()
        {
            // The failed requests answered in 0.1 ms, much faster than the 10 ms of the successful ones.
            List<K6Point> points =
            [
                .. BuildRequests(10, atMs: 0, milliseconds: 10),
                .. BuildRequests(90, atMs: 0, milliseconds: 0.1, failed: true),
            ];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            Assert.Equal(10, result.AverageRequestDurationMs.Value);
            Assert.Equal(10, result.P95RequestDurationMs.Value);
            Assert.Equal(10, result.P99RequestDurationMs.Value);
        }

        [Fact]
        public void EveryRequestFailed_HasNoThroughputAndNoResponseTimes()
        {
            List<K6Point> points = [.. BuildRequests(5, atMs: 500, failed: true), .. BuildRequests(5, atMs: 1500, failed: true), BuildUsers(1, atMs: 2000)];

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
        public void SomeRequestsFailed_SamplesTheThroughputOfSuccessfulRequestsOnly()
        {
            // The first request at 0.5 s; by 1 s 10 more succeeded and 10 failed.
            List<K6Point> points =
            [
                .. BuildRequests(1, atMs: 500),
                .. BuildRequests(10, atMs: 900),
                .. BuildRequests(10, atMs: 900, failed: true),
                BuildUsers(2, atMs: 1000),
            ];
            var oneSecondIn = Start.AddSeconds(1);
            List<ApiThroughputSample> expected = [BuildSample(oneSecondIn, 20, 11, 2)];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            Assert.Equal(expected, result.ThroughputSamples);
        }

        [Fact]
        public void SeveralRequests_MeasuresFromTheFirstRequestToTheLast()
        {
            // k6 ran 4 s, but the requests ended between 0.5 s and 2.5 s: 10 requests after the first in those 2 s.
            List<K6Point> points = [.. BuildRequests(1, atMs: 500), .. BuildRequests(9, atMs: 1500), .. BuildRequests(1, atMs: 2500)];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(4), Completed);
            Assert.Equal(TimeSpan.FromSeconds(2), result.TotalDuration);
            Assert.Equal(5, result.RequestsPerSecond.Value);
        }

        [Fact]
        public void OneRequest_TakesTheTimeKSixRanAndNoRate()
        {
            List<K6Point> points = [.. BuildRequests(1, atMs: 500)];
            var wallDuration = TimeSpan.FromSeconds(4);

            var result = LoadTestSummary.Summarize(points, Start, wallDuration, Completed);
            Assert.Equal(1, result.TotalRequests.Value);
            Assert.Equal(wallDuration, result.TotalDuration);
            Assert.Equal(0, result.RequestsPerSecond.Value);
        }

        [Fact]
        public void ResponseTimes_TakeNearestRankPercentiles()
        {
            // 1 ms to 100 ms: the 95th percentile is the 95th value, the 99th the 99th.
            var points = Enumerable.Range(1, 100).SelectMany(milliseconds => BuildRequests(1, atMs: 0, milliseconds)).Reverse().ToList();

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            Assert.Equal(50.5, result.AverageRequestDurationMs.Value);
            Assert.Equal(95, result.P95RequestDurationMs.Value);
            Assert.Equal(99, result.P99RequestDurationMs.Value);
        }

        [Fact]
        public void EachPercentile_IsBoundedByItsOrderStatistics()
        {
            // 1 ms to 1,000 ms. P95 is the 950th: ranks 950 ∓ 1.96 × √(950 × 0.05) ≈ 950 ∓ 13.5 give the 936th and 964th
            // times, 14 ms either side. P99 is the 990th: 990 ∓ 6.2 give the 983rd and 997th, 7 ms either side.
            var points = Enumerable.Range(1, 1000).SelectMany(milliseconds => BuildRequests(1, atMs: 0, milliseconds)).ToList();

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            var p95Margin = Assert.IsType<Option<ResponseTimeMs>.Some>(result.P95MarginMs).Value;
            var p99Margin = Assert.IsType<Option<ResponseTimeMs>.Some>(result.P99MarginMs).Value;
            Assert.Equal(14, p95Margin.Value);
            Assert.Equal(7, p99Margin.Value);
        }

        [Fact]
        public void TooFewRequestsToBoundThe99thPercentile_LeavesItsMarginUnknown()
        {
            // 100 requests: the 99th percentile's interval would reach the 101st time. The 95th's runs from the 90th to the
            // 100th, 5 ms either side.
            var points = Enumerable.Range(1, 100).SelectMany(milliseconds => BuildRequests(1, atMs: 0, milliseconds)).ToList();

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            var p95Margin = Assert.IsType<Option<ResponseTimeMs>.Some>(result.P95MarginMs).Value;
            Assert.Equal(5, p95Margin.Value);
            Assert.IsType<Option<ResponseTimeMs>.None>(result.P99MarginMs);
        }

        [Fact]
        public void EveryRequestTookTheSameTime_GivesThePercentilesTheTimesResolution()
        {
            // Times are kept to 0.01 ms, so a percentile is never known closer than that.
            var points = BuildRequests(1000, atMs: 0, milliseconds: 0.5).ToList();

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            var p95Margin = Assert.IsType<Option<ResponseTimeMs>.Some>(result.P95MarginMs).Value;
            var p99Margin = Assert.IsType<Option<ResponseTimeMs>.Some>(result.P99MarginMs).Value;
            Assert.Equal(0.01, p95Margin.Value);
            Assert.Equal(0.01, p99Margin.Value);
        }

        [Fact]
        public void FewRequests_TakesTheSlowestAsTheHighPercentiles()
        {
            List<K6Point> points = [.. BuildRequests(1, atMs: 0, milliseconds: 2.004), .. BuildRequests(1, atMs: 0, milliseconds: 9.876)];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            Assert.Equal(5.94, result.AverageRequestDurationMs.Value);
            Assert.Equal(9.88, result.P95RequestDurationMs.Value);
            Assert.Equal(9.88, result.P99RequestDurationMs.Value);
        }

        [Fact]
        public void NoRequests_IsZero()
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
        public void VirtualUserCountChanges_SamplesThroughputAtEachCount()
        {
            // The first request at 0.5 s, 10 more by 1 s, 30 in the next second, 5 in the half second after.
            List<K6Point> points =
            [
                .. BuildRequests(1, atMs: 500),
                .. BuildRequests(10, atMs: 900),
                BuildUsers(2, atMs: 1000),
                .. BuildRequests(30, atMs: 1500),
                BuildUsers(2, atMs: 2000),
                .. BuildRequests(5, atMs: 2200),
                BuildUsers(1, atMs: 2500),
            ];
            var oneSecondIn = Start.AddSeconds(1);
            var twoSecondsIn = Start.AddSeconds(2);
            var twoAndAHalfSecondsIn = Start.AddMilliseconds(2500);
            List<ApiThroughputSample> expected =
            [
                BuildSample(oneSecondIn, 20, 11, 2),
                BuildSample(twoSecondsIn, 30, 41, 2),
                BuildSample(twoAndAHalfSecondsIn, 10, 46, 1),
            ];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(3), Completed);
            Assert.Equal(expected, result.ThroughputSamples);
        }

        [Fact]
        public void PointsOutOfTimeOrder_CountInTheSampleOfTheirTime()
        {
            // k6 writes its points in batches: requests timed before a sample can come after it, and the other way round.
            List<K6Point> points =
            [
                .. BuildRequests(1, atMs: 0),
                .. BuildRequests(5, atMs: 1500),
                BuildUsers(1, atMs: 1000),
                .. BuildRequests(10, atMs: 500),
                BuildUsers(1, atMs: 2000),
            ];
            int[] counts = [11, 16];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(2), Completed);
            var cumulative = result.ThroughputSamples.Select(sample => sample.CumulativeRequestCount.Value);
            Assert.Equal(counts, cumulative);
        }

        [Fact]
        public void RequestsTimedAtTheSampleTime_CountInThatSample()
        {
            // Several requests share the sample's time: all of them count, none of the later ones.
            List<K6Point> points =
            [
                .. BuildRequests(2, atMs: 500),
                .. BuildRequests(3, atMs: 1000),
                .. BuildRequests(4, atMs: 1001),
                BuildUsers(1, atMs: 1000),
                BuildUsers(1, atMs: 2000),
            ];
            int[] counts = [5, 9];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(2), Completed);
            var cumulative = result.ThroughputSamples.Select(sample => sample.CumulativeRequestCount.Value);
            Assert.Equal(counts, cumulative);
        }

        [Fact]
        public void TwoSamplesShareATime_GivesTheSecondNoRate()
        {
            List<K6Point> points = [BuildUsers(1, atMs: 1000), .. BuildRequests(3, atMs: 1000), BuildUsers(1, atMs: 1000)];
            double[] noRates = [0.0, 0.0];

            var result = LoadTestSummary.Summarize(points, Start, TimeSpan.FromSeconds(1), Completed);
            var rates = result.ThroughputSamples.Select(sample => sample.RequestsPerSecond.Value);
            Assert.Equal(noRates, rates);
        }
    }
}
