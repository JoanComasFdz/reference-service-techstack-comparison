using System;

namespace PerformanceTester.Functional;

/// <summary>
/// Runs a side effect on one case of a <see cref="Result{TSuccess,TFailure}"/>, instead of a <c>Match</c> with an empty arm.
/// </summary>
public static class ResultSideEffectExtensions
{
    /// <summary>
    /// Runs <paramref name="onSuccess"/> for its side effect when the result is a success; the result flows through unchanged.
    /// <code>
    /// found.Tap(LogServiceDiscovered);
    /// </code>
    /// </summary>
    public static Result<T, E> Tap<T, E>(this Result<T, E> result, Action<T> onSuccess)
    {
        if (result is Result<T, E>.Success success)
        {
            onSuccess(success.Value);
        }

        return result;
    }

    /// <summary>
    /// Runs <paramref name="onFailure"/> for its side effect when the result is a failure; the result flows through
    /// unchanged.
    /// </summary>
    public static Result<T, E> TapFailure<T, E>(this Result<T, E> result, Action<E> onFailure)
    {
        if (result is Result<T, E>.Failure failure)
        {
            onFailure(failure.Error);
        }

        return result;
    }
}
