using PerformanceTester.Functional;

namespace PerformanceTester.Setup.Polling;

/// <summary>
/// Runs an attempt until it succeeds, at most a given number of times, waiting between attempts. The next attempt
/// (and the wait before it) only happens when the previous one failed, and there is no wait after the last one. No clock is read: the number of attempts is fixed up front, so it doesn't depend on how long any
/// attempt takes.
/// </summary>
internal static class Retry
{
    /// <summary>
    /// How many attempts <paramref name="interval"/> apart fit in <paramref name="timeout"/>:
    /// <c>⌈timeout / interval⌉</c>, and always at least one.
    /// </summary>
    public static int CountAttemptsWithin(TimeSpan timeout, TimeSpan interval)
    {
        var attempts = Math.Ceiling(timeout / interval);
        return Math.Max(1, (int)attempts);
    }

    /// <summary>
    /// Runs <paramref name="attempt"/> up to <paramref name="maxAttempts"/> times, waiting
    /// <paramref name="interval"/> after each failure, and returns the first success or, if none succeeds, the last
    /// failure. The attempt receives its number, from 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="maxAttempts"/> is less than 1.</exception>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public static Task<Result<T, TError>> RunUntilSuccessAsync<T, TError>(
        Func<int, CancellationToken, Task<Result<T, TError>>> attempt,
        int maxAttempts,
        TimeSpan interval,
        CancellationToken cancellationToken) =>
        RunUntilSuccessAsync(attempt, error => true, (number, error) => { }, maxAttempts, interval, cancellationToken);

    /// <summary>
    /// Runs <paramref name="attempt"/> up to <paramref name="maxAttempts"/> times, waiting
    /// <paramref name="interval"/> after each failure that <paramref name="isRetried"/> accepts, and returns the first
    /// success, the first failure it doesn't accept, or the last failure. The attempt receives its number, from 1.
    /// <paramref name="onRetry"/> receives each failure that is tried again, with its attempt's number, before the
    /// wait: the caller says what a retry means (a log line). The failure that is returned never reaches it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="maxAttempts"/> is less than 1.</exception>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public static async Task<Result<T, TError>> RunUntilSuccessAsync<T, TError>(
        Func<int, CancellationToken, Task<Result<T, TError>>> attempt,
        Func<TError, bool> isRetried,
        Action<int, TError> onRetry,
        int maxAttempts,
        TimeSpan interval,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);

        for (var number = 1; ; number++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await attempt(number, cancellationToken);
            var last = number >= maxAttempts;
            var finished = result.Match(succeeded => true, failed => last || !isRetried(failed.Error));
            if (finished)
            {
                return result;
            }

            var attempted = number;
            result.TapFailure(error => onRetry(attempted, error));
            await Task.Delay(interval, cancellationToken);
        }
    }
}
