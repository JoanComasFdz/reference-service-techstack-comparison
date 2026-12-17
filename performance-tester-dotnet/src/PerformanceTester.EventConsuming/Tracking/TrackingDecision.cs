namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// A tracking call and what its session decided, carried out of the consumer's gate to be acted on.
/// </summary>
internal sealed record TrackingDecision(ActiveTracking Active, TrackingStep Step);
