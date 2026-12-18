using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// One call to <see cref="EventConsumer.TrackEventsAsync"/>: how many events it waits for, how many arrived, and when
/// the last one did. The timeout is an <em>inactivity</em> timeout: it counts from the last event, not from the start,
/// so a slow service that keeps making progress isn't cut off.
/// </summary>
/// <param name="Expected">The events to wait for.</param>
/// <param name="InactivityTimeout">The longest wait for the next event.</param>
/// <param name="Received">The events received so far.</param>
/// <param name="LastEventAt">When the last event arrived, or when tracking started.</param>
internal sealed record TrackingSession(EventCount Expected, TimeSpan InactivityTimeout, int Received, DateTimeOffset LastEventAt)
{
    /// <summary>A session that starts at <paramref name="now"/> with no events received.</summary>
    public static TrackingSession Start(EventCount expected, TimeSpan inactivityTimeout, DateTimeOffset now) =>
        new(expected, inactivityTimeout, 0, now);

    /// <summary>Whether the expected count was reached. True from the start when no events are expected.</summary>
    public bool TargetReached => Received >= Expected.Value;

    /// <summary>
    /// Right after starting: the target is already reached when no events are expected; otherwise the session waits.
    /// </summary>
    public TrackingStep OnStart() =>
        TargetReached
            ? new TrackingStep.Reached(this)
            : new TrackingStep.Waiting(this);

    /// <summary>
    /// One more event, received at <paramref name="now"/>: the session goes on, or the target is reached.
    /// </summary>
    public TrackingStep OnEvent(DateTimeOffset now)
    {
        var next = this with { Received = Received + 1, LastEventAt = now };
        return next.TargetReached
            ? new TrackingStep.Reached(next)
            : new TrackingStep.Waiting(next);
    }

    /// <summary>
    /// A periodic check at <paramref name="now"/>: the session goes on, or it timed out because no event arrived for
    /// longer than <see cref="InactivityTimeout"/>.
    /// </summary>
    public TrackingStep OnCheck(DateTimeOffset now)
    {
        var quiet = now - LastEventAt;
        if (quiet <= InactivityTimeout)
        {
            return new TrackingStep.Waiting(this);
        }

        var reason = TimeoutReason();
        return new TrackingStep.TimedOut(this, reason);
    }

    /// <summary>The failure message for an inactivity timeout, as Orchestration reports it.</summary>
    public string TimeoutReason() => string.Create(
        CultureInfo.InvariantCulture,
        $"Inactivity timeout expired: No events received for {InactivityTimeout.TotalSeconds}s (received {Received}/{Expected})");
}
