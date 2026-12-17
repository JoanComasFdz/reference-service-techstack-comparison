using System;

namespace PerformanceTester.Functional;

/// <summary>
/// For results that can't be failures: values whose source or arithmetic already guarantees the rule.
/// </summary>
public static class ResultInvariantExtensions
{
    /// <summary>
    /// Returns the success value. A failure here means a broken invariant (a bug), so it throws.
    /// </summary>
    /// <remarks>
    /// Use only where a failure is impossible by construction: a value the operating system or the runtime
    /// guarantees (a thread count, <c>Environment.ProcessorCount</c>), the result of a clamp, or a test that
    /// builds a known value. For input that can be invalid, compose the <c>Result</c> instead.
    /// </remarks>
    /// <exception cref="InvalidOperationException">When <paramref name="result"/> is a failure.</exception>
    public static T OrThrow<T, E>(this Result<T, E> result) =>
        result.Match(
            success => success.Value,
            failure => throw new InvalidOperationException($"Broken invariant: {failure.Error}"));
}
