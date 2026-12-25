namespace PerformanceTester.Functional;

/// <summary>
/// Turns a <see cref="Nullable{T}"/> from a boundary that uses <c>null</c>, such as a JSON record, into an
/// <see cref="Option{T}"/>, where it enters code of its own.
/// </summary>
public static class NullableOptionExtensions
{
    /// <summary>
    /// The value, or <c>None</c> when it is <c>null</c>.
    /// <code>
    /// var p95 = api.P95ResponseTimeMs.ToOption();
    /// </code>
    /// </summary>
    public static Option<T> ToOption<T>(this T? value)
        where T : struct
    {
        return value is { } known ? new Option<T>.Some(known) : new Option<T>.None();
    }
}
