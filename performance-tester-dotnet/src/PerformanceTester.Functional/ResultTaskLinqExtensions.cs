using System;
using System.Threading.Tasks;

namespace PerformanceTester.Functional;

/// <summary>
/// LINQ query syntax over asynchronous results (<c>Task&lt;Result&lt;T, E&gt;&gt;</c>), so a sequence of asynchronous
/// steps that each may fail reads as one query:
/// <code>
/// var run =
///     from processId in RunSetupAsync(config, ct)
///     from eventTest in RunEventTestAsync(processId, config, ct)
///     select new RunResult(processId, eventTest);
/// </code>
/// Each step starts only when the previous one succeeded; the first failure is the query's result.
/// </summary>
public static class ResultTaskLinqExtensions
{
    /// <summary>
    /// Projects the success value of the awaited result. Enables <c>select</c>.
    /// </summary>
    public static async Task<Result<U, TError>> Select<T, TError, U>(
        this Task<Result<T, TError>> resultTask,
        Func<T, U> selector)
    {
        var result = await resultTask;
        return result.Select(selector);
    }

    /// <summary>
    /// Runs <paramref name="bind"/> on the awaited success value, then projects both values. Enables a second
    /// <c>from</c>. A failure short-circuits: <paramref name="bind"/> isn't called.
    /// </summary>
    public static async Task<Result<V, TError>> SelectMany<T, TError, U, V>(
        this Task<Result<T, TError>> resultTask,
        Func<T, Task<Result<U, TError>>> bind,
        Func<T, U, V> project)
    {
        var result = await resultTask;
        if (result is not Result<T, TError>.Success success)
        {
            var failure = (Result<T, TError>.Failure)result;
            return new Result<V, TError>.Failure(failure.Error);
        }

        var next = await bind(success.Value);
        return next.Select(value => project(success.Value, value));
    }
}
