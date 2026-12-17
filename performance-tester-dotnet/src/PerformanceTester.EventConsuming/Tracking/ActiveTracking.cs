using PerformanceTester.Functional;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// The tracking call in progress: its session, the caller waiting for the outcome, and the caller's progress
/// callback. Kept by <see cref="EventConsumer"/> while <see cref="EventConsumer.TrackEventsAsync"/> runs, because the
/// events arrive on RabbitMQ's callback, not on the caller's.
/// </summary>
internal sealed record ActiveTracking(
    TrackingSession Session,
    TaskCompletionSource<Result<Unit, string>> Outcome,
    Action<EventConsumerProgress> ReportProgress);
