using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on <see cref="EventConsumer"/>, on its facade, and on the progress it reported.
/// </summary>
public static class EventConsumingAssertions
{
    /// <summary>
    /// Asserts that throughput samples were collected, each with a positive cumulative count.
    /// </summary>
    public static AssertingThat<EventConsumer> HasValidThroughputSamples(this AssertingThat<EventConsumer> assertingThat)
    {
        var samples = assertingThat.InstanceToAssert.GetThroughputSamples();
        Assert.NotEmpty(samples);
        foreach (var sample in samples)
        {
            Assert.True(sample.CumulativeEventCount > 0, $"Cumulative count must be positive: {sample.CumulativeEventCount}");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that no throughput sample was collected.
    /// </summary>
    public static AssertingThat<EventConsumer> HasNoThroughputSamples(this AssertingThat<EventConsumer> assertingThat)
    {
        var samples = assertingThat.InstanceToAssert.GetThroughputSamples();
        Assert.Empty(samples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the samples cover only the tracking call that started at <paramref name="trackingStartedAt"/>:
    /// the cumulative count ends at <paramref name="expectedCount"/>, not counting earlier calls, and the first
    /// sample's window started no earlier than the call, so its rate is at least its events over the time since then.
    /// </summary>
    public static AssertingThat<EventConsumer> MeasuredOnlyTheTrackingCall(
        this AssertingThat<EventConsumer> assertingThat,
        DateTimeOffset trackingStartedAt,
        EventCount expectedCount)
    {
        var samples = assertingThat.InstanceToAssert.GetThroughputSamples();
        Assert.NotEmpty(samples);
        var first = samples.First();
        var last = samples.Last();
        Assert.Equal(expectedCount.Value, last.CumulativeEventCount.Value);
        var sinceCall = (first.Timestamp - trackingStartedAt).TotalSeconds;
        var lowestRate = first.CumulativeEventCount.Value / sinceCall;
        Assert.True(
            first.ThroughputEventsPerSecond >= lowestRate,
            $"The first sample spans more than the tracking call: {first.ThroughputEventsPerSecond.Value:F2} events/s for {first.CumulativeEventCount} events, {sinceCall:F2}s after the call started");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the last connect failed because RabbitMQ can't be reached.
    /// </summary>
    public static AssertingThat<EventConsuming> FailedToConnectBecauseRabbitMqIsUnreachable(this AssertingThat<EventConsuming> assertingThat)
    {
        var connected = assertingThat.InstanceToAssert.Connected;
        var outcome = Assert.IsType<Option<Result<Unit, string>>.Some>(connected).Value;
        var failure = Assert.IsType<Result<Unit, string>.Failure>(outcome);
        Assert.StartsWith("RabbitMQ can't be reached", failure.Error, StringComparison.Ordinal);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the tracking outcome is a success.
    /// </summary>
    public static async Task Succeeds(this AssertingThat<Task<Result<Unit, string>>> assertingThat)
    {
        var outcome = await assertingThat.InstanceToAssert;
        outcome.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected tracking to succeed, but: {failure.Error}"));
    }

    /// <summary>
    /// Asserts that tracking <paramref name="expectedCount"/> events fails with the inactivity timeout message, having
    /// received <paramref name="expectedReceivedCount"/>: a failure value, not an exception.
    /// </summary>
    public static async Task TimesOutTracking(
        this AssertingThat<EventConsumer> assertingThat,
        EventCount expectedCount,
        TimeSpan inactivityTimeout,
        int expectedReceivedCount)
    {
        var tracked = await assertingThat.InstanceToAssert.TrackEventsAsync(expectedCount, inactivityTimeout, _ => { });
        var failure = Assert.IsType<Result<Unit, string>.Failure>(tracked);
        Assert.Contains("Inactivity timeout expired", failure.Error);
        Assert.Contains($"{expectedReceivedCount}/{expectedCount}", failure.Error);
    }

    /// <summary>
    /// Asserts that tracking with <paramref name="invalidTimeout"/> throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static async Task ThrowsArgumentOutOfRangeForTimeout(
        this AssertingThat<EventConsumer> assertingThat,
        TimeSpan invalidTimeout)
    {
        var ten = EventCount.Parse(10).OrThrow();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => assertingThat.InstanceToAssert.TrackEventsAsync(ten, invalidTimeout, _ => { }));
    }

    /// <summary>
    /// Asserts that tracking was reported as started, then as having reached its target.
    /// </summary>
    public static AssertingThat<ProgressRecorder<EventConsumerProgress>> ReportedStartedThenReached(
        this AssertingThat<ProgressRecorder<EventConsumerProgress>> assertingThat)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var inOrder = EventConsumerProgressQueries.ReportedInOrder<EventConsumerProgress.TrackingStarted, EventConsumerProgress.TargetReached>(received);
        Assert.True(inOrder, $"Expected TrackingStarted then TargetReached, but received: {string.Join(", ", received.Select(p => p.GetType().Name))}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least <paramref name="minimumCount"/> events were reported received.
    /// </summary>
    public static AssertingThat<ProgressRecorder<EventConsumerProgress>> ReportedAtLeast(
        this AssertingThat<ProgressRecorder<EventConsumerProgress>> assertingThat,
        int minimumCount)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var count = EventConsumerProgressQueries.CountReceived(received);
        Assert.True(count >= minimumCount, $"Expected at least {minimumCount} events, but {count} were reported");
        return assertingThat;
    }
}
