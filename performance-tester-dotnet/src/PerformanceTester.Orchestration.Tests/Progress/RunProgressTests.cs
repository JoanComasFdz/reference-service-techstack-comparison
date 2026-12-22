using PerformanceTester.ApiLoadTesting;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.EventConsuming;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Progress;

namespace PerformanceTester.Orchestration.Tests.Progress;

public sealed class RunProgressTests
{
    private static readonly DateTimeOffset LastReport = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly EventCount Hundred = EventCount.Parse(100).OrThrow();
    private static readonly EventCount Forty = EventCount.Parse(40).OrThrow();
    private static readonly Option<TestRunProgress> Nothing = new Option<TestRunProgress>.None();

    [Fact]
    public void FromEvents_WhenAnEventArrivesAfterTheInterval_ShouldReportTheEventsConsumed()
    {
        var now = LastReport + RunProgress.EventInterval;
        var received = new EventConsumerProgress.EventReceived(Forty, Hundred);
        var consumed = new TestRunProgress.EventsConsumed(Forty, Hundred);
        var report = new Option<TestRunProgress>.Some(consumed);
        var expected = new EventProgressStep(now, report);

        var step = RunProgress.FromEvents(LastReport, now, received);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void FromEvents_WhenAnEventArrivesWithinTheInterval_ShouldReportNothing()
    {
        var now = LastReport.AddMilliseconds(199);
        var received = new EventConsumerProgress.EventReceived(Forty, Hundred);
        var expected = new EventProgressStep(LastReport, Nothing);

        var step = RunProgress.FromEvents(LastReport, now, received);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void FromEvents_WhenTheLastEventArrives_ShouldReportTheEventTestCompleted()
    {
        var now = LastReport.AddMilliseconds(10);
        var reached = new EventConsumerProgress.TargetReached(Hundred);
        var completed = new TestRunProgress.PhaseCompleted(TestPhase.EventTest, "Complete");
        var report = new Option<TestRunProgress>.Some(completed);
        var expected = new EventProgressStep(LastReport, report);

        var step = RunProgress.FromEvents(LastReport, now, reached);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void FromEvents_WhenTrackingStartsOrTimesOut_ShouldReportNothing()
    {
        var now = LastReport.AddSeconds(5);
        var started = new EventConsumerProgress.TrackingStarted(Hundred, TimeSpan.FromSeconds(30));
        var timedOut = new EventConsumerProgress.TimedOut(Forty, Hundred);
        var expected = new EventProgressStep(LastReport, Nothing);

        var afterStart = RunProgress.FromEvents(LastReport, now, started);
        var afterTimeout = RunProgress.FromEvents(LastReport, now, timedOut);
        Assert.Equal(expected, afterStart);
        Assert.Equal(expected, afterTimeout);
    }

    [Fact]
    public void FromApi_WhenRequestsAreCounted_ShouldReportThem()
    {
        var duration = LoadDuration.Parse(TimeSpan.FromSeconds(30)).OrThrow();
        var requests = RequestCount.Parse(4210).OrThrow();
        var failed = RequestCount.Parse(3).OrThrow();
        var elapsed = TimeSpan.FromSeconds(12.5);
        var counted = new ApiLoadTesterProgress.RequestsCounted(elapsed, duration, requests, failed);
        var expected = new TestRunProgress.ApiRequestsCounted(elapsed, TimeSpan.FromSeconds(30), 4210);

        var report = RunProgress.FromApi(counted);
        var some = Assert.IsType<Option<TestRunProgress>.Some>(report);
        Assert.Equal(expected, some.Value);
    }

    [Fact]
    public void FromApi_WhenK6StartsOrFinishes_ShouldReportNothing()
    {
        var duration = LoadDuration.Parse(TimeSpan.FromSeconds(30)).OrThrow();
        var started = new ApiLoadTesterProgress.TestStarted(duration);
        var finished = new ApiLoadTesterProgress.TestFinished(RequestCount.Zero, RequestCount.Zero);

        var afterStart = RunProgress.FromApi(started);
        var afterFinish = RunProgress.FromApi(finished);
        Assert.IsType<Option<TestRunProgress>.None>(afterStart);
        Assert.IsType<Option<TestRunProgress>.None>(afterFinish);
    }
}
