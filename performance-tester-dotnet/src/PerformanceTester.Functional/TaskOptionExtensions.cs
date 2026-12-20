using System.Threading.Tasks;

namespace PerformanceTester.Functional;

/// <summary>
/// Awaits a <see cref="Task{T}"/> without throwing, for the places where cancellation is a value, not an exception.
/// </summary>
public static class TaskOptionExtensions
{
    /// <summary>
    /// Waits for <paramref name="task"/>: <c>Some</c> with its result when it succeeds, <c>None</c> when it is
    /// cancelled or fails. Nothing is thrown.
    /// </summary>
    public static async Task<Option<T>> AwaitAsOptionAsync<T>(this Task<T> task)
    {
        await ((Task)task).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return task.IsCompletedSuccessfully
            ? new Option<T>.Some(task.Result)
            : new Option<T>.None();
    }
}
