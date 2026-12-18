using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-negative double types (>= 0).
/// Derived types inherit validation via <see cref="Parse{T}"/>.
/// Provides comparison operators. It has no arithmetic: a difference of two values is not always non-negative, and
/// the result's type would be the base type, not the derived one. Arithmetic is done on <see cref="Value"/>, and its
/// result parsed if it is a value object again.
/// </summary>
public record NonNegativeDouble : IComparable<NonNegativeDouble>
{
    /// <summary>The validated non-negative value.</summary>
    public double Value { get; }

    /// <summary>Initializes a new instance with the given value.</summary>
    protected NonNegativeDouble(double value) => Value = value;

    /// <inheritdoc/>
    public sealed override string ToString() => Value.ToString(CultureInfo.InvariantCulture);


    /// <summary>
    /// The check shared by derived value objects' <c>Parse</c>.
    /// </summary>
    protected static Result<T, string> Parse<T>(double value, string displayName, Func<double, T> factory)
        where T : NonNegativeDouble
    {
        // Written this way so that NaN fails too, as it did before.
        if (!(value >= 0))
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"{displayName} cannot be negative (got: {value})");
            return new Result<T, string>.Failure(message);
        }

        var parsed = factory(value);
        return new Result<T, string>.Success(parsed);
    }

    /// <inheritdoc/>
    public int CompareTo(NonNegativeDouble? other) => other is null ? 1 : Value.CompareTo(other.Value);

#pragma warning disable CS1591 // Operators are self-documenting
    // -- Same-type comparison --

    public static bool operator <(NonNegativeDouble left, NonNegativeDouble right) => left.Value < right.Value;

    public static bool operator <=(NonNegativeDouble left, NonNegativeDouble right) => left.Value <= right.Value;

    public static bool operator >(NonNegativeDouble left, NonNegativeDouble right) => left.Value > right.Value;

    public static bool operator >=(NonNegativeDouble left, NonNegativeDouble right) => left.Value >= right.Value;

    // -- Comparison with double --

    public static bool operator <(NonNegativeDouble left, double right) => left.Value < right;

    public static bool operator <(double left, NonNegativeDouble right) => left < right.Value;

    public static bool operator <=(NonNegativeDouble left, double right) => left.Value <= right;

    public static bool operator <=(double left, NonNegativeDouble right) => left <= right.Value;

    public static bool operator >(NonNegativeDouble left, double right) => left.Value > right;

    public static bool operator >(double left, NonNegativeDouble right) => left > right.Value;

    public static bool operator >=(NonNegativeDouble left, double right) => left.Value >= right;

    public static bool operator >=(double left, NonNegativeDouble right) => left >= right.Value;
#pragma warning restore CS1591
}
