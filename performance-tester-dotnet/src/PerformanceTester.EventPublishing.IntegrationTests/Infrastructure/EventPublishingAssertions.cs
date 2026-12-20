using System.Text.Json;
using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;
using Xunit;

namespace PerformanceTester.EventPublishing.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on <see cref="EventPublisher"/>. Each one calls the publisher and checks what it returned or threw.
/// </summary>
public static class EventPublishingAssertions
{
    /// <summary>
    /// Asserts that publishing <paramref name="count"/> events succeeds, reports that count, and took some time.
    /// </summary>
    public static async Task PublishesEvents(this AssertingThat<EventPublisher> assertingThat, EventCount count)
    {
        var metrics = await PublishSuccessfullyAsync(assertingThat.InstanceToAssert, count);
        Assert.True(metrics.Duration > TimeSpan.Zero, $"Expected a positive duration, but was {metrics.Duration}");
    }

    /// <summary>
    /// Asserts that publishing <paramref name="count"/> events succeeds at
    /// <paramref name="minimumEventsPerSecond"/> or more.
    /// </summary>
    public static async Task PublishesEventsAtLeastAt(
        this AssertingThat<EventPublisher> assertingThat,
        EventCount count,
        double minimumEventsPerSecond)
    {
        var metrics = await PublishSuccessfullyAsync(assertingThat.InstanceToAssert, count);
        Assert.True(
            metrics.EventsPerSecond >= minimumEventsPerSecond,
            $"Expected throughput >= {minimumEventsPerSecond} events/sec, but was {metrics.EventsPerSecond.Value:F2}");
    }

    /// <summary>
    /// Asserts that publishing no events succeeds, with a count and a throughput of 0.
    /// </summary>
    public static async Task PublishesNothing(this AssertingThat<EventPublisher> assertingThat)
    {
        var none = EventCount.Parse(0).OrThrow();
        var metrics = await PublishSuccessfullyAsync(assertingThat.InstanceToAssert, none);
        Assert.Equal(0.0, metrics.EventsPerSecond.Value);
    }

    /// <summary>
    /// Asserts that publishing is cancelled with an <see cref="OperationCanceledException"/> (not wrapped in another
    /// exception) when <paramref name="cancellationToken"/> is cancelled while publishing.
    /// </summary>
    public static async Task ThrowsOperationCanceledWhilePublishing(
        this AssertingThat<EventPublisher> assertingThat,
        EventCount count,
        CancellationToken cancellationToken)
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => assertingThat.InstanceToAssert.PublishEventsAsync(count, cancellationToken));
    }

    /// <summary>
    /// Asserts that publishing throws <see cref="InvalidOperationException"/> because the publisher isn't connected.
    /// </summary>
    public static async Task ThrowsNotConnectedWhenPublishing(this AssertingThat<EventPublisher> assertingThat)
    {
        var one = EventCount.Parse(1).OrThrow();
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => assertingThat.InstanceToAssert.PublishEventsAsync(one));
        Assert.Contains("Not connected", exception.Message);
    }

    /// <summary>
    /// Asserts that connecting succeeds.
    /// </summary>
    public static async Task Connects(this AssertingThat<EventPublisher> assertingThat)
    {
        var connected = await assertingThat.InstanceToAssert.ConnectAsync();
        connected.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected to connect, but failed: {failure.Error}"));
    }

    /// <summary>
    /// Asserts that connecting returns a failure (not an exception) that says the connection failed.
    /// </summary>
    public static async Task FailsToConnect(this AssertingThat<EventPublisher> assertingThat)
    {
        var connected = await assertingThat.InstanceToAssert.ConnectAsync();
        var error = connected.Match(success => "", failure => failure.Error);
        Assert.StartsWith("Failed to connect to RabbitMQ", error);
    }

    /// <summary>
    /// Asserts that <paramref name="queueName"/> comes to hold at least <paramref name="count"/> messages within
    /// 10 seconds: the published events were routed to it. Publishing has no confirms, so the broker may still be
    /// routing them when publishing returns; the queue's count is read until it is reached.
    /// </summary>
    public static async Task QueueHoldsAtLeast(
        this AssertingThat<IntegrationTesting.RabbitMQ> assertingThat,
        string queueName,
        EventCount count)
    {
        using var expiry = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var messageCount = await assertingThat.InstanceToAssert.GetQueueMessageCountAsync(queueName);
        while (messageCount < count.Value && !expiry.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), CancellationToken.None);
            messageCount = await assertingThat.InstanceToAssert.GetQueueMessageCountAsync(queueName);
        }

        Assert.True(
            messageCount >= count.Value,
            $"Expected at least {count} messages in queue within 10 s, but found {messageCount}");
    }

    /// <summary>
    /// Asserts that publishing <paramref name="count"/> events twice sends the same devices and status changes, in
    /// the same order, with a new ID for every event. Reads the <c>2 × count</c> messages from
    /// <paramref name="queueName"/>, which must be bound to the exchange and empty.
    /// </summary>
    public static async Task PublishesTheSameContentEveryCall(
        this AssertingThat<EventPublisher> assertingThat,
        IChannel channel,
        string queueName,
        EventCount count)
    {
        await PublishSuccessfullyAsync(assertingThat.InstanceToAssert, count);
        await PublishSuccessfullyAsync(assertingThat.InstanceToAssert, count);
        var events = await ReadEventsAsync(channel, queueName, count.Value * 2);
        var first = events.Take(count.Value).ToList();
        var second = events.Skip(count.Value).ToList();
        var firstContent = first.Select(published => published.Content).ToList();
        var secondContent = second.Select(published => published.Content).ToList();
        var ids = events.Select(published => published.Id).Distinct().Count();
        var devices = firstContent.Select(content => content.DeviceId).Distinct().Count();
        Assert.Equal(firstContent, secondContent);
        Assert.Equal(events.Count, ids);
        Assert.True(devices > 1, "Expected the events to be for several devices");
    }

    private static async Task<IReadOnlyList<PublishedEvent>> ReadEventsAsync(IChannel channel, string queueName, int count)
    {
        using var expiry = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var events = new List<PublishedEvent>();
        while (events.Count < count && !expiry.IsCancellationRequested)
        {
            var message = await channel.BasicGetAsync(queueName, autoAck: true);
            if (message is null)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), CancellationToken.None);
                continue;
            }

            var published = ToPublishedEvent(message.Body);
            events.Add(published);
        }

        Assert.Equal(count, events.Count);
        return events;
    }

    private static PublishedEvent ToPublishedEvent(ReadOnlyMemory<byte> body)
    {
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        var data = root.GetProperty("data");
        var deviceId = data.GetProperty("deviceId").GetString()!;
        var previousStatus = data.GetProperty("previousStatus").GetString()!;
        var currentStatus = data.GetProperty("currentStatus").GetString()!;
        var content = new EventContent(deviceId, previousStatus, currentStatus);
        var id = root.GetProperty("id").GetString()!;
        return new PublishedEvent(id, content);
    }

    private sealed record EventContent(string DeviceId, string PreviousStatus, string CurrentStatus);

    private sealed record PublishedEvent(string Id, EventContent Content);

    private static async Task<PublishMetrics> PublishSuccessfullyAsync(EventPublisher publisher, EventCount count)
    {
        var published = await publisher.PublishEventsAsync(count);
        var metrics = published.Match(
            success => success.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected publishing to succeed, but it failed: {failure.Error}"));
        Assert.Equal(count, metrics.EventCount);
        return metrics;
    }
}
