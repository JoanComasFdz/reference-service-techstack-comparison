using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-negative integer types (>= 0).
/// Derived types inherit validation via <see cref="Parse{T}"/>.
/// Provides comparison operators. It has no arithmetic: a sum or a difference of two counts is not always a valid
/// count, and its type would be the base type. A derived value object offers the operation that can't fail instead
/// (<c>SampleCount.Next()</c>); other arithmetic is done on <see cref="Value"/>, and its result parsed if it is a
/// value object again.
/// </summary>
public record NonNegativeInt : IComparable<NonNegativeInt>
{
    /// <summary>The validated non-negative value.</summary>
    public int Value { get; }

    /// <summary>Initializes a new instance with the given value.</summary>
    protected NonNegativeInt(int value) => Value = value;

    /// <inheritdoc/>
    public sealed override string ToString() => Value.ToString();


    /// <summary>
    /// The check shared by derived value objects' <c>Parse</c>.
    /// </summary>
    protected static Result<T, string> Parse<T>(int value, string displayName, Func<int, T> factory)
        where T : NonNegativeInt => value >= 0
            ? new Result<T, string>.Success(factory(value))
            : new Result<T, string>.Failure($"{displayName} cannot be negative (got: {value})");

    /// <inheritdoc/>
    public int CompareTo(NonNegativeInt? other) => other is null ? 1 : Value.CompareTo(other.Value);

#pragma warning disable CS1591 // Operators are self-documenting
    // -- Same-type comparison --

    public static bool operator <(NonNegativeInt left, NonNegativeInt right) => left.Value < right.Value;

    public static bool operator <=(NonNegativeInt left, NonNegativeInt right) => left.Value <= right.Value;

    public static bool operator >(NonNegativeInt left, NonNegativeInt right) => left.Value > right.Value;

    public static bool operator >=(NonNegativeInt left, NonNegativeInt right) => left.Value >= right.Value;

    // -- Comparison with int --

    public static bool operator <(NonNegativeInt left, int right) => left.Value < right;

    public static bool operator <(int left, NonNegativeInt right) => left < right.Value;

    public static bool operator <=(NonNegativeInt left, int right) => left.Value <= right;

    public static bool operator <=(int left, NonNegativeInt right) => left <= right.Value;

    public static bool operator >(NonNegativeInt left, int right) => left.Value > right;

    public static bool operator >(int left, NonNegativeInt right) => left > right.Value;

    public static bool operator >=(NonNegativeInt left, int right) => left.Value >= right;

    public static bool operator >=(int left, NonNegativeInt right) => left >= right.Value;
#pragma warning restore CS1591
}
