using System.Threading.Channels;

namespace PerformanceTester.IntegrationTesting.Progress;

/// <summary>
/// Records the progress a slice reports, so a test can wait for a condition instead of sleeping.
/// Pass <see cref="Report"/> as the slice's progress callback.
/// </summary>
/// <remarks>
/// <para>
/// The slice reports from its own threads; the test reads on its thread. A channel hands the
/// reports over, so there is no lock: <see cref="Report"/> only writes to the channel, and the
/// list of received progress is touched only by the test, one await at a time.
/// </para>
/// <para>
/// Wait conditions are pure functions over everything received so far, for example
/// <c>received =&gt; HighestSampleCount(received) &gt;= 5</c>.
/// </para>
/// </remarks>
/// <typeparam name="T">The slice's progress type.</typeparam>
public sealed class ProgressRecorder<T>
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    private static readonly UnboundedChannelOptions ChannelOptions = new() { SingleReader = true, SingleWriter = false };

    private readonly Channel<T> _channel = Channel.CreateUnbounded<T>(ChannelOptions);

    private readonly List<T> _received = [];

    /// <summary>
    /// Records <paramref name="progress"/>. Safe to call from any thread.
    /// </summary>
    public void Report(T progress) => _channel.Writer.TryWrite(progress);

    /// <summary>
    /// Everything reported so far, in order.
    /// </summary>
    public IReadOnlyList<T> Received
    {
        get
        {
            Drain();
            return [.. _received];
        }
    }

    /// <summary>
    /// Waits until <paramref name="condition"/> holds for everything received so far.
    /// </summary>
    /// <param name="condition">A pure function over the progress received, in order.</param>
    /// <param name="timeout">How long to wait (default 30 seconds).</param>
    /// <exception cref="TimeoutException">When the condition doesn't hold in time; lists what was received.</exception>
    public async Task WaitUntilAsync(Func<IReadOnlyList<T>, bool> condition, TimeSpan? timeout = null)
    {
        var limit = timeout ?? DefaultTimeout;
        using var expiry = new CancellationTokenSource(limit);

        Drain();
        while (!condition(_received))
        {
            var next = _channel.Reader.ReadAsync(expiry.Token).AsTask();
            await ((Task)next).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            if (!next.IsCompletedSuccessfully)
            {
                throw new TimeoutException(
                    $"Condition not met after {limit.TotalSeconds}s. " +
                    $"Received {_received.Count}: [{string.Join(", ", _received)}]");
            }

            _received.Add(next.Result);
        }
    }

    private void Drain()
    {
        while (_channel.Reader.TryRead(out var progress))
        {
            _received.Add(progress);
        }
    }
}
