using Dunet;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// What <see cref="TrackingSession"/> decides after an event or a check.
/// </summary>
[Union]
internal partial record TrackingStep
{
    /// <summary>Keep waiting, in <paramref name="Session"/>.</summary>
    partial record Waiting(TrackingSession Session);

    /// <summary>The expected count was reached: tracking succeeds.</summary>
    partial record Reached(TrackingSession Session);

    /// <summary>No event arrived for longer than the inactivity timeout: tracking fails with <paramref name="Reason"/>.</summary>
    partial record TimedOut(TrackingSession Session, string Reason);
}
