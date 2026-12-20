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
    /// <returns>What publishing returned; or the publish's failure, else the tracking's.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public static async Task<Result<T, string>> RunAsync<T>(
        Func<CancellationToken, Task<Result<Unit, string>>> track,
        Func<Task<Result<T, string>>> publish,
        CancellationToken cancellationToken)
    {
        using var stopTracking = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var tracking = track(stopTracking.Token);
        var publishing = StartAsync(publish);
        await ((Task)publishing).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var publishFailed = !publishing.IsCompletedSuccessfully || publishing.Result is Result<T, string>.Failure;
        if (publishFailed)
        {
            await stopTracking.CancelAsync();
        }

        await ((Task)tracking).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var published = await publishing;
        return await published.BindAsync(value => TrackedAsync(tracking, value));
    }

    /// <summary>Runs <paramref name="publish"/> so that even an exception it throws before its first await lands in the task.</summary>
    private static async Task<Result<T, string>> StartAsync<T>(Func<Task<Result<T, string>>> publish) => await publish();

    private static async Task<Result<T, string>> TrackedAsync<T>(Task<Result<Unit, string>> tracking, T published)
    {
        var consumed = await tracking;
        return consumed.Select(_ => published);
    }
}
