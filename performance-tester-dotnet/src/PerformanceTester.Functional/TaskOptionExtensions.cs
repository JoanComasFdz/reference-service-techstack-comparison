using System.Threading.Tasks;

namespace PerformanceTester.Functional;

/// <summary>
/// Awaits a <see cref="Task{T}"/> for the places where cancellation is a value, not an exception.
/// </summary>
public static class TaskOptionExtensions
{
    /// <summary>
    /// Waits for <paramref name="task"/>: <c>Some</c> with its result when it succeeds, <c>None</c> when it is
    /// cancelled. A fault is a bug, not a value, so its exception is rethrown.
    /// </summary>
    public static async Task<Option<T>> AwaitCancellationAsNoneAsync<T>(this Task<T> task)
    {
        await ((Task)task).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return task.IsCanceled
            ? new Option<T>.None()
            : new Option<T>.Some(await task);
    }
}
