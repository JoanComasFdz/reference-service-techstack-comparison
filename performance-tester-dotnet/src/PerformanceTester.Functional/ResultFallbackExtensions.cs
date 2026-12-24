using System;

namespace PerformanceTester.Functional;

/// <summary>
/// Leaves a <see cref="Result{TSuccess,TFailure}"/> for a plain value, turning a failure into one.
/// </summary>
public static class ResultFallbackExtensions
{
    /// <summary>
    /// The success value, or what <paramref name="onFailure"/> makes of the error. <paramref name="onFailure"/> runs only
    /// on a failure, so it may log, or throw for a failure that ends the caller.
    /// <code>
    /// var ram = detected.ValueOr(reason => ReadRamFromProc(reason, fromProc));
    /// </code>
    /// </summary>
    public static T ValueOr<T, E>(this Result<T, E> result, Func<E, T> onFailure)
    {
        return result is Result<T, E>.Success success ? success.Value : onFailure(((Result<T, E>.Failure)result).Error);
    }
}
