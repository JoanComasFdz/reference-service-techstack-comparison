using Dunet;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// What <see cref="EventTracking.Decide"/> decides at a tick.
/// </summary>
[Union]
internal partial record TrackingDecision
{
    /// <summary>Keep waiting, with <paramref name="Next"/>.</summary>
    partial record Waiting(EventTracking Next, int Received);

    /// <summary>The expected count was reached: tracking succeeds, with the last window sampled.</summary>
    partial record Reached(EventTracking Final, int Received);

    /// <summary>No event arrived for longer than the inactivity timeout: tracking fails with <paramref name="Reason"/>.</summary>
    partial record TimedOut(EventTracking Final, int Received, string Reason);
}
