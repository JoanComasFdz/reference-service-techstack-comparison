using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.Reading;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.Reading;

public sealed class OutputReaderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly LoadDuration ThirtySeconds = LoadDuration.Parse(TimeSpan.FromSeconds(30)).OrThrow();

    private static readonly ReadingState Starting = ReadingState.StartAt(Start, ThirtySeconds);

    private static readonly DateTimeOffset SoonAfter = Start.AddMilliseconds(100);

    private static string FormatLine(string metric, string value, string expectedResponse = "true")
    {
        return $$$$"""{"metric":"{{{{metric}}}}","type":"Point","data":{"time":"2026-12-17T12:00:00.1Z","value":{{{{value}}}},"tags":{"expected_response":"{{{{expectedResponse}}}}"}}}""";
    }

    private static RequestCount ParseCount(int value) => RequestCount.Parse(value).OrThrow();

    public sealed class Decide
    {
        [Fact]
        public void ARequestIsMade_CountsItAndKeepsThePoint()
        {
            var line = FormatLine("http_reqs", "1");
            var point = new K6Point.RequestMade(SoonAfter, Succeeded: true);
            var expectedState = Starting with { Requests = ParseCount(1) };
            IReadOnlyList<ReadingAction> expectedActions = [new ReadingAction.KeepPoint(point)];

            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(expectedState, step.Next);
            Assert.Equal(expectedActions, step.Actions);
        }

        [Fact]
        public void ARequestFailed_CountsTheRequestAndTheFailure()
        {
            var line = FormatLine("http_reqs", "1", expectedResponse: "false");
            var expected = Starting with { Requests = ParseCount(1), Failed = ParseCount(1) };

            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(expected, step.Next);
        }

        [Fact]
        public void ARequestIsTimed_KeepsThePointWithoutCountingIt()
        {
            var line = FormatLine("http_req_duration", "3.5", expectedResponse: "false");

            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(Starting, step.Next);
            Assert.Single(step.Actions);
        }

        [Fact]
        public void AMetricNotInUse_DoesNothing()
        {
            var line = FormatLine("http_req_waiting", "0.4");

            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(Starting, step.Next);
            Assert.Empty(step.Actions);
        }

        [Theory]
        [InlineData("""{"metric":"http_reqs","type":"Point","data":{"time":"2026-12""")]
        [InlineData("""running (00m01.0s), 1/1 VUs, 120 complete and 0 interrupted iterations""")]
        [InlineData("""{"metric":"http_reqs","type":"Point","data":{"value":1}}""")]
        public void ALineCannotBeRead_CountsAndFlagsIt(string line)
        {
            var expectedState = Starting with { Unreadable = Starting.Unreadable.Next() };
            IReadOnlyList<ReadingAction> expectedActions = [new ReadingAction.LogUnreadable(line)];

            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(expectedState, step.Next);
            Assert.Equal(expectedActions, step.Actions);
        }

        [Theory]
        [InlineData("")]
        [InlineData("""{"type":"Metric","data":{"name":"http_reqs","type":"counter"},"metric":"http_reqs"}""")]
        [InlineData("""{"metric":"http_req_waiting","type":"Point","data":{"time":"2026-12""")]
        public void ALineIsSkippedOnPurpose_DoesNotCountItAsUnreadable(string line)
        {
            var step = OutputReader.Decide(Starting, line, SoonAfter);
            Assert.Equal(Starting, step.Next);
            Assert.Empty(step.Actions);
        }

        [Fact]
        public void TheIntervalHasPassed_ReportsTheCountsAndRemembersWhen()
        {
            var counted = Starting with { Requests = ParseCount(41), Failed = ParseCount(2) };
            var line = FormatLine("http_reqs", "1");
            var now = Start + OutputReader.ProgressInterval;
            var point = new K6Point.RequestMade(SoonAfter, Succeeded: true);
            var requests = ParseCount(42);
            var failed = ParseCount(2);
            var progress = new ApiLoadTesterProgress.RequestsCounted(OutputReader.ProgressInterval, ThirtySeconds, requests, failed);
            var expectedState = counted with { Requests = ParseCount(42), LastReport = now };
            IReadOnlyList<ReadingAction> expectedActions = [new ReadingAction.KeepPoint(point), new ReadingAction.Report(progress)];

            var step = OutputReader.Decide(counted, line, now);
            Assert.Equal(expectedState, step.Next);
            Assert.Equal(expectedActions, step.Actions);
        }

        [Fact]
        public void TheIntervalHasPassedOnASkippedLine_StillReports()
        {
            var line = FormatLine("iterations", "1");
            var now = Start.AddSeconds(1);
            var progress = new ApiLoadTesterProgress.RequestsCounted(TimeSpan.FromSeconds(1), ThirtySeconds, RequestCount.Zero, RequestCount.Zero);
            IReadOnlyList<ReadingAction> expected = [new ReadingAction.Report(progress)];

            var step = OutputReader.Decide(Starting, line, now);
            Assert.Equal(expected, step.Actions);
        }

        [Fact]
        public void TheIntervalHasNotPassed_DoesNotReport()
        {
            var reported = Starting with { LastReport = Start.AddSeconds(1) };
            var line = FormatLine("iterations", "1");
            var now = Start.AddMilliseconds(1499);

            var step = OutputReader.Decide(reported, line, now);
            Assert.Empty(step.Actions);
            Assert.Equal(reported, step.Next);
        }
    }
}
