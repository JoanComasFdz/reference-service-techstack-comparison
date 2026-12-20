using System;

namespace PerformanceTester.Functional;

/// <summary>
/// Runs a side effect on the value of an <see cref="Option{T}"/>, instead of a <c>Match</c> with an empty <c>None</c> arm.
/// </summary>
public static class OptionSideEffectExtensions
{
    /// <summary>
    /// Runs <paramref name="onSome"/> for its side effect when there is a value; the option flows through unchanged.
    /// <code>
    /// command.Tap(screen.Apply);
    /// </code>
    /// </summary>
    public static Option<T> Tap<T>(this Option<T> option, Action<T> onSome)
    {
        if (option is Option<T>.Some some)
        {
            onSome(some.Value);
        }

        return option;
    }
}
