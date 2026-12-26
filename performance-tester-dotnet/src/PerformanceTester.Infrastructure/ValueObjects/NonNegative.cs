using System.Globalization;
using System.Numerics;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-negative numbers (>= 0): counts (<c>NonNegative&lt;int, TSelf&gt;</c>) and measured values
/// (<c>NonNegative&lt;double, TSelf&gt;</c>). Derived types inherit validation via <c>Parse</c>; NaN fails too.
/// Provides comparison operators. It has no arithmetic: a sum or a difference of two values is not always a valid
/// value, and its type would be the base type. A derived value object offers the operation that can't fail instead
/// (<c>SampleCount.Next()</c>); other arithmetic is done on <see cref="Value"/>, and its result parsed if it is a
/// value object again. Abstract, and never a parameter type: code takes the derived concept.
/// </summary>
/// <typeparam name="T">The number.</typeparam>
/// <typeparam name="TSelf">The derived value object, so that only two values of the same concept compare.</typeparam>
public abstract record NonNegative<T, TSelf> : IComparable<TSelf>
    where T : INumber<T>
    where TSelf : NonNegative<T, TSelf>
{
    /// <summary>The validated non-negative value.</summary>
    public T Value { get; }

    /// <summary>Initializes a new instance with the given value.</summary>
    protected NonNegative(T value) => Value = value;

    /// <inheritdoc/>
    public sealed override string ToString() => Value.ToString(null, CultureInfo.InvariantCulture);

    /// <summary>
    /// The check shared by derived value objects' <c>Parse</c>.
    /// </summary>
    protected static Result<TSelf, string> Parse(T value, string displayName, Func<T, TSelf> factory)
    {
        // Written this way so that NaN fails too.
        if (!(value >= T.Zero))
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"{displayName} cannot be negative (got: {value})");
            return new Result<TSelf, string>.Failure(message);
        }

        var parsed = factory(value);
        return new Result<TSelf, string>.Success(parsed);
    }

    /// <inheritdoc/>
    public int CompareTo(TSelf? other) => other is null ? 1 : Value.CompareTo(other.Value);

    // -- Comparison of two values of the same concept: a CpuPercent never compares with a MemoryPercent --

    /// <summary>Whether <paramref name="left"/> is less than <paramref name="right"/>.</summary>
    public static bool operator <(NonNegative<T, TSelf> left, TSelf right) => left.Value < right.Value;

    /// <summary>Whether <paramref name="left"/> is less than or equal to <paramref name="right"/>.</summary>
    public static bool operator <=(NonNegative<T, TSelf> left, TSelf right) => left.Value <= right.Value;

    /// <summary>Whether <paramref name="left"/> is greater than <paramref name="right"/>.</summary>
    public static bool operator >(NonNegative<T, TSelf> left, TSelf right) => left.Value > right.Value;

    /// <summary>Whether <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</summary>
    public static bool operator >=(NonNegative<T, TSelf> left, TSelf right) => left.Value >= right.Value;

    // -- Comparison with the number --

    /// <summary>Whether <paramref name="left"/> is less than <paramref name="right"/>.</summary>
    public static bool operator <(NonNegative<T, TSelf> left, T right) => left.Value < right;

    /// <summary>Whether <paramref name="left"/> is less than <paramref name="right"/>.</summary>
    public static bool operator <(T left, NonNegative<T, TSelf> right) => left < right.Value;

    /// <summary>Whether <paramref name="left"/> is less than or equal to <paramref name="right"/>.</summary>
    public static bool operator <=(NonNegative<T, TSelf> left, T right) => left.Value <= right;

    /// <summary>Whether <paramref name="left"/> is less than or equal to <paramref name="right"/>.</summary>
    public static bool operator <=(T left, NonNegative<T, TSelf> right) => left <= right.Value;

    /// <summary>Whether <paramref name="left"/> is greater than <paramref name="right"/>.</summary>
    public static bool operator >(NonNegative<T, TSelf> left, T right) => left.Value > right;

    /// <summary>Whether <paramref name="left"/> is greater than <paramref name="right"/>.</summary>
    public static bool operator >(T left, NonNegative<T, TSelf> right) => left > right.Value;

    /// <summary>Whether <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</summary>
    public static bool operator >=(NonNegative<T, TSelf> left, T right) => left.Value >= right;

    /// <summary>Whether <paramref name="left"/> is greater than or equal to <paramref name="right"/>.</summary>
    public static bool operator >=(T left, NonNegative<T, TSelf> right) => left >= right.Value;
}
