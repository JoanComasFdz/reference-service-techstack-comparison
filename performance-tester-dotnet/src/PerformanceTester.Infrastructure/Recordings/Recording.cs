using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Recordings;

/// <summary>
/// A monitor's sampling loop, from <see cref="StartAsync"/> to <see cref="StopAsync"/>, and what it recorded. The loop
/// is given a token that stopping cancels: it ends on it and returns its samples.
/// </summary>
/// <typeparam name="TSamples">What the loop records.</typeparam>
/// <remarks>
/// One recording is one measured window: a monitor starts a new one for every window, so there is no second start and
/// no start after a stop to guard against.
/// </remarks>
public sealed class Recording<TSamples> : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop;
    private readonly Task<TSamples> _loop;

    private Recording(CancellationTokenSource stop, Task<TSamples> loop)
    {
        _stop = stop;
        _loop = loop;
    }

    /// <summary>
    /// Starts <paramref name="loop"/>, and waits until it reports through its first argument that it has its first
    /// sample (a success) or can't take one (a failure, with the reason). A loop that ends without reporting fails
    /// with "<paramref name="what"/> stopped before collecting a sample". On a failure the loop has stopped when this
    /// returns.
    /// </summary>
    /// <param name="what">What is recorded, for the failure message: "Process monitoring of PID 42".</param>
    /// <param name="loop">The sampling loop: it reports its start, and ends when the token is cancelled.</param>
    /// <param name="cancellationToken">Stops waiting for the first sample, and the loop with it.</param>
    /// <returns>The running recording; or why it couldn't start.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public static async Task<Result<Recording<TSamples>, string>> StartAsync(
        string what,
        Func<Action<Result<Unit, string>>, CancellationToken, Task<TSamples>> loop,
        CancellationToken cancellationToken)
    {
        var firstSample = new TaskCompletionSource<Result<Unit, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stop = new CancellationTokenSource();
        var running = loop(started => firstSample.TrySetResult(started), stop.Token);
        var recording = new Recording<TSamples>(stop, running);
        var waiting = WaitForFirstSampleAsync(what, firstSample.Task, running).WaitAsync(cancellationToken);
        await ((Task)waiting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (waiting.IsCanceled)
        {
            await recording.DisposeAsync();
            cancellationToken.ThrowIfCancellationRequested();
        }

        var started = await waiting;
        return await started.Match(
            success => Started(recording),
            failure => recording.StopThenFailAsync(failure.Error));
    }

    /// <summary>
    /// Stops the loop, and returns what it recorded. Stopping again returns the same samples.
    /// </summary>
    /// <exception cref="Exception">Whatever the loop threw: an unexpected error in a loop is a bug, and propagates.</exception>
    public async Task<TSamples> StopAsync()
    {
        if (!_loop.IsCompleted)
        {
            await _stop.CancelAsync();
        }

        return await _loop;
    }

    /// <summary>
    /// Stops the loop if it still runs, without its samples or its errors: the cleanup of a run that ended some other
    /// way. Call <see cref="StopAsync"/> for the samples.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (!_loop.IsCompleted)
        {
            await _stop.CancelAsync();
        }

        await ((Task)_loop).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        _stop.Dispose();
    }

    /// <summary>
    /// The loop's first report; or, when the loop ended without one, a failure (and the loop's error, if it threw).
    /// </summary>
    private static async Task<Result<Unit, string>> WaitForFirstSampleAsync(
        string what,
        Task<Result<Unit, string>> firstSample,
        Task<TSamples> loop)
    {
        await Task.WhenAny(firstSample, loop);
        if (firstSample.IsCompleted)
        {
            return await firstSample;
        }

        await loop;
        return new Result<Unit, string>.Failure($"{what} stopped before collecting a sample");
    }

    private static Task<Result<Recording<TSamples>, string>> Started(Recording<TSamples> recording)
    {
        var started = new Result<Recording<TSamples>, string>.Success(recording);
        return Task.FromResult<Result<Recording<TSamples>, string>>(started);
    }

    private async Task<Result<Recording<TSamples>, string>> StopThenFailAsync(string error)
    {
        await StopAsync();
        await DisposeAsync();
        return new Result<Recording<TSamples>, string>.Failure(error);
    }
}
