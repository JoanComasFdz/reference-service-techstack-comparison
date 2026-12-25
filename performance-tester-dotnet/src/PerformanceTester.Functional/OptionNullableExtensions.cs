namespace PerformanceTester.Functional;

/// <summary>
/// Leaves an <see cref="Option{T}"/> of a reference type for <c>null</c>, where an API or a file shape expects it.
/// </summary>
public static class OptionNullableExtensions
{
    /// <summary>
    /// The value, or <c>null</c> when there is none. Only for a boundary that takes <c>null</c>, such as a JSON record.
    /// <code>
    /// Manufacturer = ram.Manufacturer.ToNullable(),
    /// </code>
    /// </summary>
    public static T? ToNullable<T>(this Option<T> option)
        where T : class
    {
        return option is Option<T>.Some some ? some.Value : null;
    }
}
