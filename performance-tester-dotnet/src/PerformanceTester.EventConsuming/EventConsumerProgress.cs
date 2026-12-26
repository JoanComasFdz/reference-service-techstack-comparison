using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// What happens while <see cref="ConsumerConnection.TrackEventsAsync"/> waits for events, reported to its progress
/// callback.
/// </summary>
[Union]
public partial record EventConsumerProgress
{
    /// <summary>Tracking started: it waits for <paramref name="Expected"/> events.</summary>
    partial record TrackingStarted(EventCount Expected, InactivityTimeout InactivityTimeout);

    /// <summary>An event arrived: <paramref name="Received"/> of <paramref name="Expected"/> so far.</summary>
    partial record EventReceived(EventCount Received, EventCount Expected);

    /// <summary>The expected count was reached; tracking succeeds. Reported once, after the last EventReceived.</summary>
    partial record TargetReached(EventCount Received);

    /// <summary>No event arrived for longer than the inactivity timeout; tracking fails.</summary>
    partial record TimedOut(EventCount Received, EventCount Expected);
}
