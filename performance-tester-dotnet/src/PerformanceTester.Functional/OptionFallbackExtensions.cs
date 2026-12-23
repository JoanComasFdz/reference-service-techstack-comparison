namespace PerformanceTester.Functional;

/// <summary>
/// Leaves an <see cref="Option{T}"/> for a plain value, with a fallback for <c>None</c>.
/// </summary>
public static class OptionFallbackExtensions
{
    /// <summary>
    /// The value, or <paramref name="fallback"/> when there is none. The fallback is evaluated either way: pass a
    /// value, not a call with side effects (use <c>Match</c> for that).
    /// <code>
    /// var container = typed.RabbitMq.ValueOr(app.RabbitMqContainerName);
    /// </code>
    /// </summary>
    public static T ValueOr<T>(this Option<T> option, T fallback)
    {
        return option is Option<T>.Some some ? some.Value : fallback;
    }
}
