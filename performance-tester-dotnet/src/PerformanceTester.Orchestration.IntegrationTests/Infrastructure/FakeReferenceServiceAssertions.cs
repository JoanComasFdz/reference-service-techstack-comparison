using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Fakes;
using PerformanceTester.Reporting;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions that compare a <see cref="TestReport"/> with what the <see cref="FakeReferenceService"/> it measured
/// counted and timed itself.
/// </summary>
public static class FakeReferenceServiceAssertions
{
    /// <summary>
    /// Asserts that the service received exactly the warmup's <paramref name="warmupEvents"/> and the event test's events,
    /// and published one answer to each: the tester published every event once and tracked the same number of answers.
    /// </summary>
    public static AssertingThat<FakeReferenceService> AnsweredEveryEventTheTesterPublished(
        this AssertingThat<FakeReferenceService> assertingThat,
        TestReport report,
        int warmupEvents)
    {
        var service = assertingThat.InstanceToAssert;
        var expected = warmupEvents + report.Configuration.NumEvents;
        Assert.Equal(expected, service.EventsReceived);
        Assert.Equal(expected, service.AnswersPublished);
        Assert.Equal(report.Configuration.NumEvents, report.Results.Phase2Consume.EventsStored);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the event rate the report gives is the rate at which the service answered the event test's events,
    /// timed by the service from the first event it received to its last answer: no higher (the tester's window holds
    /// the service's), and at most 10 % lower (the tester's window adds only the trips through RabbitMQ at both ends).
    /// </summary>
    public static AssertingThat<FakeReferenceService> AnsweredAtTheRateTheTesterReports(
        this AssertingThat<FakeReferenceService> assertingThat,
        TestReport report)
    {
        var events = report.Configuration.NumEvents;
        var answered = assertingThat.InstanceToAssert.Answered;
        var eventTest = answered.TakeLast(events).ToList();
        var serviceSeconds = (eventTest[^1].Published - eventTest[0].Received).TotalSeconds;
        var serviceRate = events / serviceSeconds;
        var reported = report.Results.Phase2Consume.ThroughputEventsPerSec;
        Assert.InRange(reported, serviceRate * 0.9, serviceRate);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the service served the reads the report counts, plus the warmup's <paramref name="warmupCalls"/>,
    /// and at most one more per worker: a read in flight when k6 stopped isn't counted by k6.
    /// </summary>
    public static AssertingThat<FakeReferenceService> ServedTheReadsTheTesterCounted(
        this AssertingThat<FakeReferenceService> assertingThat,
        TestReport report,
        int warmupCalls)
    {
        var read = report.Results.Phase3Api;
        var counted = warmupCalls + read.TotalRequests;
        var workers = report.Configuration.ApiConcurrentWorkers;
        Assert.Equal(0, read.ErrorCount);
        Assert.InRange(assertingThat.InstanceToAssert.ReadsReceived, counted, counted + workers);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the service confirmed the writes the report counts as successful, plus the warmup's
    /// <paramref name="warmupCalls"/>, and at most one more per worker (in flight when k6 stopped).
    /// </summary>
    public static AssertingThat<FakeReferenceService> ConfirmedTheWritesTheTesterCounted(
        this AssertingThat<FakeReferenceService> assertingThat,
        TestReport report,
        int warmupCalls)
    {
        var write = Assert.IsType<ApiResults>(report.Results.Phase4WriteApi);
        var counted = warmupCalls + write.SuccessCount;
        var workers = report.Configuration.ApiConcurrentWorkers;
        Assert.Equal(0, write.ErrorCount);
        Assert.InRange(assertingThat.InstanceToAssert.WritesConfirmed, counted, counted + workers);
        return assertingThat;
    }
}
