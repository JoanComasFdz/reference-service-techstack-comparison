using PerformanceTester.Functional;

namespace PerformanceTester.Cli.Tests;

/// <summary>
/// The error of a <see cref="Result{TSuccess,TFailure}"/> in a test, which fails when the result is a success.
/// </summary>
internal static class Results
{
    /// <summary>The error; throws, naming the value, when <paramref name="result"/> is a success.</summary>
    public static E ReadError<T, E>(Result<T, E> result) =>
        result.Match(
            success => throw new InvalidOperationException($"Expected a failure, but it succeeded: {success.Value}"),
            failure => failure.Error);
}
