using System.Globalization;
using System.Numerics;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-negative numbers (>= 0): counts (<c>NonNegative&lt;int&gt;</c>) and measured values
/// (<c>NonNegative&lt;double&gt;</c>). Derived types inherit validation via <see cref="Parse{TDerived}"/>; NaN fails too.
/// Provides comparison operators. It has no arithmetic: a sum or a difference of two values is not always a valid
/// value, and its type would be the base type. A derived value object offers the operation that can't fail instead
/// (<c>SampleCount.Next()</c>); other arithmetic is done on <see cref="Value"/>, and its result parsed if it is a
/// value object again. Abstract, and never a parameter type: code takes the derived concept.
/// </summary>
/// <typeparam name="T">The number.</typeparam>
public abstract record NonNegative<T> : IComparable<NonNegative<T>>
    where T : INumber<T>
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
    protected static Result<TDerived, string> Parse<TDerived>(T value, string displayName, Func<T, TDerived> factory)
        where TDerived : NonNegative<T>
    {
        // Written this way so that NaN fails too.
        if (!(value >= T.Zero))
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"{displayName} cannot be negative (got: {value})");
            return new Result<TDerived, string>.Failure(message);
        }

        var parsed = factory(value);
        return new Result<TDerived, string>.Success(parsed);
    }

    /// <inheritdoc/>
    public int CompareTo(NonNegative<T>? other) => other is null ? 1 : Value.CompareTo(other.Value);

#pragma warning disable CS1591 // Operators are self-documenting
    // -- Same-type comparison --

    public static bool operator <(NonNegative<T> left, NonNegative<T> right) => left.Value < right.Value;

    public static bool operator <=(NonNegative<T> left, NonNegative<T> right) => left.Value <= right.Value;

    public static bool operator >(NonNegative<T> left, NonNegative<T> right) => left.Value > right.Value;

    public static bool operator >=(NonNegative<T> left, NonNegative<T> right) => left.Value >= right.Value;

    // -- Comparison with the number --

    public static bool operator <(NonNegative<T> left, T right) => left.Value < right;

    public static bool operator <(T left, NonNegative<T> right) => left < right.Value;

    public static bool operator <=(NonNegative<T> left, T right) => left.Value <= right;

    public static bool operator <=(T left, NonNegative<T> right) => left <= right.Value;

    public static bool operator >(NonNegative<T> left, T right) => left.Value > right;

    public static bool operator >(T left, NonNegative<T> right) => left > right.Value;

    public static bool operator >=(NonNegative<T> left, T right) => left.Value >= right;

    public static bool operator >=(T left, NonNegative<T> right) => left >= right.Value;
#pragma warning restore CS1591
}
