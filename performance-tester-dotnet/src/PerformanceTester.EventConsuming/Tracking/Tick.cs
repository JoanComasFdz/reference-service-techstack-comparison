namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// What the consumer counted by <paramref name="Now"/>: the moment a tracking call decides on.
/// </summary>
/// <param name="Now">When the tick happened.</param>
/// <param name="Received">The events received since the tracking call started.</param>
/// <param name="LastEventAt">When the last event arrived, or when the tracking call started if none has.</param>
internal sealed record Tick(DateTimeOffset Now, int Received, DateTimeOffset LastEventAt);
