using PerformanceTester.Functional;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// Wakes the tracking call in progress when the consumer's total count reaches <paramref name="Count"/>, so the call
/// returns with the last event and not at the next tick.
/// </summary>
/// <param name="Count">The consumer's total count at which the call's target is reached.</param>
internal sealed record TargetSignal(int Count)
{
    private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the count was reached.</summary>
    public Task Reached => _reached.Task;

    /// <summary>Signals <see cref="Reached"/> when <paramref name="received"/>, the consumer's total count, reached <see cref="Count"/>.</summary>
    public Unit SignalWhenReached(int received)
    {
        if (received >= Count)
        {
            _reached.TrySetResult();
        }

        return Unit.Value;
    }
}
