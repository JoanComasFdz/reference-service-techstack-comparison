using JoanComasFdz.AssertingThat;
using PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.EventConsuming.IntegrationTests;

/// <summary>
/// Integration tests for <see cref="EventConsumer"/> against a real RabbitMQ (Testcontainers). The test publishes
/// with the production EventPublisher, to the routing key the consumer listens on.
/// </summary>
public sealed class EventConsumerTests(ITestOutputHelper output) : IntegrationTest(output)
{
    private const string ExchangeName = "referenceservice.comparison";
    private const string RoutingKey = "instrument.status.changed";

    // A queue per test, so tests can run in parallel.
    private static string GenerateQueueName() => $"performancetesterdotnet-{Guid.NewGuid():N}";

    private async Task StartConsumingAsync()
    {
        var queueName = GenerateQueueName();
        System.CreateEventConsuming(queueName);
        await System.RabbitMQ.DeclareExchangeAsync(ExchangeName);
        await System.RabbitMQ.DeclareAndBindQueueAsync(queueName, ExchangeName, RoutingKey);
        await System.RabbitMQ.PurgeQueueAsync(queueName);
        await System.EventConsuming.StartAsync();
    }

    [Fact]
    public async Task TrackEventsAsync_WhenEventsArePublished_ShouldSucceedWhenTheTargetIsReached()
    {
        // 200 events, so the 500 ms sampling interval yields throughput samples.
        var eventCount = EventCount.Parse(200).OrThrow();
        await StartConsumingAsync();
        var tracking = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), _ => { });

        await System.PublishEvents(eventCount);
        var samples = await Asserting.That(tracking).Succeeds();

        await System.EventConsuming.StopAsync();
        Asserting.That(samples).AreValidThroughputSamples();
    }

    [Fact]
    public async Task TrackEventsAsync_WhenNoEventsArrive_ShouldFailWithTheInactivityTimeout()
    {
        var eventCount = EventCount.Parse(10).OrThrow();
        await StartConsumingAsync();

        await Asserting.That(System.EventConsuming.Consumer)
            .TimesOutTracking(eventCount, inactivityTimeout: TimeSpan.FromSeconds(2), expectedReceivedCount: 0);

        await System.EventConsuming.StopAsync();
    }

    [Fact]
    public async Task TrackEventsAsync_WhenNoEventsAreExpected_ShouldSucceedWithoutWaitingForOne()
    {
        var none = EventCount.Parse(0).OrThrow();
        await StartConsumingAsync();
        var progress = new ProgressRecorder<EventConsumerProgress>();
        var tracking = System.EventConsuming.Consumer.TrackEventsAsync(none, TimeSpan.FromSeconds(30), progress.Report);
        await Asserting.That(tracking).Succeeds();

        Asserting.That(progress).ReportedStartedThenReached();
        await System.EventConsuming.StopAsync();
    }

    [Fact]
    public async Task TrackEventsAsync_WhenSlowButProgressing_ShouldNotTimeOut()
    {
        // Events 2 s apart with a 10 s inactivity timeout: the timeout counts from the last event, not from the start.
        const int eventCount = 5;
        var expected = EventCount.Parse(eventCount).OrThrow();
        var one = EventCount.Parse(1).OrThrow();
        await StartConsumingAsync();
        var progress = new ProgressRecorder<EventConsumerProgress>();
        var tracking = System.EventConsuming.Consumer.TrackEventsAsync(expected, TimeSpan.FromSeconds(10), progress.Report);
        await progress.WaitUntilAsync(EventConsumerProgressQueries.HasReported<EventConsumerProgress.TrackingStarted>, TimeSpan.FromSeconds(10));

        for (var published = 1; published <= eventCount; published++)
        {
            await System.PublishEvents(one);
            var target = published;
            await progress.WaitUntilAsync(received => EventConsumerProgressQueries.CountReceived(received) >= target, TimeSpan.FromSeconds(15));
            if (published < eventCount)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }

        await Asserting.That(tracking).Succeeds();
        await System.EventConsuming.StopAsync();
        Asserting.That(progress)
            .ReportedStartedThenReached()
            .ReportedAtLeast(eventCount);
    }

    [Fact]
    public async Task TrackEventsAsync_WhenTheTimeoutIsNegative_ShouldThrow()
    {
        var queueName = GenerateQueueName();
        System.CreateEventConsuming(queueName);
        var negative = TimeSpan.FromSeconds(-1);
        await Asserting.That(System.EventConsuming.Consumer).ThrowsArgumentOutOfRangeForTimeout(negative);
    }

    [Fact]
    public async Task TrackEventsAsync_WhenTrackingAgainAfterAnIdleGap_ShouldReturnSamplesOfTheNewCallOnly()
    {
        // A warmup run, then an idle gap, then the measured run: what the Orchestrator does. The measured run's first
        // sample must not span the gap (it used to report one event over the gap, about 0.1 events/s).
        var eventCount = EventCount.Parse(200).OrThrow();
        await StartConsumingAsync();
        var warmup = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), _ => { });
        await System.PublishEvents(eventCount);
        await Asserting.That(warmup).Succeeds();
        await Task.Delay(TimeSpan.FromSeconds(3));

        var trackingStartedAt = DateTimeOffset.UtcNow;
        var measured = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), _ => { });
        await System.PublishEvents(eventCount);
        var samples = await Asserting.That(measured).Succeeds();

        Asserting.That(samples).MeasuredOnlyTheTrackingCall(trackingStartedAt, eventCount);
        await System.EventConsuming.StopAsync();
    }

    [Fact]
    public async Task TrackEventsAsync_AfterConsuming_ShouldReturnValidSamples()
    {
        var eventCount = EventCount.Parse(200).OrThrow();
        await StartConsumingAsync();
        var progress = new ProgressRecorder<EventConsumerProgress>();
        var tracking = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), progress.Report);
        await progress.WaitUntilAsync(EventConsumerProgressQueries.HasReported<EventConsumerProgress.TrackingStarted>, TimeSpan.FromSeconds(10));

        await System.PublishEvents(eventCount);
        await progress.WaitUntilAsync(EventConsumerProgressQueries.HasReported<EventConsumerProgress.TargetReached>, TimeSpan.FromSeconds(30));
        var samples = await Asserting.That(tracking).Succeeds();

        await System.EventConsuming.StopAsync();
        Asserting.That(progress).ReportedStartedThenReached();
        Asserting.That(samples).AreValidThroughputSamples();
    }

    [Fact]
    public async Task ConnectAsync_WhenRabbitMqCantBeReached_ShouldFail()
    {
        var queueName = GenerateQueueName();
        System.CreateEventConsumingWithUnreachableRabbitMq(queueName);

        await System.EventConsuming.ConnectAsync();

        Asserting.That(System.EventConsuming).FailedToConnectBecauseRabbitMqIsUnreachable();
    }

    [Fact]
    public async Task TrackEventsAsync_AfterDisconnectingAndConnectingAgain_ShouldConsumeAgain()
    {
        var eventCount = EventCount.Parse(20).OrThrow();
        await StartConsumingAsync();
        var first = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), _ => { });
        await System.PublishEvents(eventCount);
        await Asserting.That(first).Succeeds();
        await System.EventConsuming.StopAsync();

        await System.EventConsuming.StartAsync();
        var second = System.EventConsuming.Consumer.TrackEventsAsync(eventCount, TimeSpan.FromSeconds(30), _ => { });
        await System.PublishEvents(eventCount);

        await Asserting.That(second).Succeeds();
        await System.EventConsuming.StopAsync();
    }

    [Fact]
    public async Task DisconnectAsync_WhenNeverConnected_ShouldDoNothing()
    {
        var queueName = GenerateQueueName();
        System.CreateEventConsuming(queueName);

        async Task DisconnectTwiceAsync()
        {
            await System.EventConsuming.StopAsync();
            await System.EventConsuming.StopAsync();
        }

        var disconnecting = DisconnectTwiceAsync();

        await Asserting.That(disconnecting).CompletesAsync();
    }
}
