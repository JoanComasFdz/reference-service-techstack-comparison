namespace PerformanceTester.Functional;

/// <summary>
/// Leaves an <see cref="Option{T}"/> of a value type for a <see cref="Nullable{T}"/>, where an API or a file shape
/// expects it.
/// </summary>
public static class OptionNullableValueExtensions
{
    /// <summary>
    /// The value, or <c>null</c> when there is none. Only for a boundary that takes <c>null</c>, such as a JSON record.
    /// <code>
    /// SpeedMhz = cpu.SpeedMhz.ToNullable(),
    /// </code>
    /// </summary>
    public static T? ToNullable<T>(this Option<T> option)
        where T : struct
    {
        return option is Option<T>.Some some ? some.Value : null;
    }
}
