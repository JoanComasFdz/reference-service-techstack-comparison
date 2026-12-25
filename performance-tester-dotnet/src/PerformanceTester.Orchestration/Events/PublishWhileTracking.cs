using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Events;

/// <summary>
/// Publishes events while tracking waits for the service to consume them. A failed publish stops the tracking at once,
/// instead of leaving it to wait out its inactivity timeout; and the tracking always ends before this returns, so
/// nothing is left running unobserved.
/// </summary>
internal static class PublishWhileTracking
{
    /// <summary>
    /// Starts <paramref name="track"/> (with a token that stops it when publishing fails), then runs
    /// <paramref name="publish"/>.
    /// </summary>
    /// <returns>
    /// What <paramref name="combine"/> makes of what publishing and tracking returned; or the publish's failure, else
    /// the tracking's.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public static async Task<Result<TResult, string>> RunAsync<TPublished, TTracked, TResult>(
        Func<CancellationToken, Task<Result<TTracked, string>>> track,
        Func<Task<Result<TPublished, string>>> publish,
        Func<TPublished, TTracked, TResult> combine,
        CancellationToken cancellationToken)
    {
        using var stopTracking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var tracking = track(stopTracking.Token);
        var publishing = StartAsync(publish);
        await ((Task)publishing).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var publishFailed = !publishing.IsCompletedSuccessfully || publishing.Result.Match(succeeded => false, failed => true);
        if (publishFailed)
        {
            await stopTracking.CancelAsync();
        }

        await ((Task)tracking).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var published = await publishing;
        return await published.BindAsync(value => AwaitTrackingAsync(tracking, value, combine));
    }

    /// <summary>Runs <paramref name="publish"/> so that even an exception it throws before its first await lands in the task.</summary>
    private static async Task<Result<T, string>> StartAsync<T>(Func<Task<Result<T, string>>> publish) => await publish();

    private static async Task<Result<TResult, string>> AwaitTrackingAsync<TPublished, TTracked, TResult>(
        Task<Result<TTracked, string>> tracking,
        TPublished published,
        Func<TPublished, TTracked, TResult> combine)
    {
        var consumed = await tracking;
        return consumed.Select(tracked => combine(published, tracked));
    }
}
