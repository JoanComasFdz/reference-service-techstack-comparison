using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-empty string types.
/// Derived types inherit validation and trimming via <see cref="Parse{T}"/>.
/// </summary>
public abstract record NonEmptyString
{
    /// <summary>The validated, trimmed string value.</summary>
    public string Value { get; }

    /// <summary>Initializes a new instance with the given value.</summary>
    protected NonEmptyString(string value) => Value = value;

    /// <summary>
    /// The value. Sealed: a derived record would otherwise print itself as <c>Name { Value = … }</c> in logs and
    /// console output. A value that must not be shown overrides <see cref="Shown"/> instead.
    /// </summary>
    public sealed override string ToString() => Shown;

    /// <summary>What <see cref="ToString"/> shows: the value, unless a derived record hides it.</summary>
    protected virtual string Shown => Value;

    /// <summary>
    /// The check shared by derived value objects' <c>Parse</c>.
    /// </summary>
    protected static Result<T, string> Parse<T>(string value, string displayName, Func<string, T> factory)
        where T : NonEmptyString
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new Result<T, string>.Failure($"{displayName} cannot be empty");
        }

        var trimmed = value.Trim();
        var parsed = factory(trimmed);
        return new Result<T, string>.Success(parsed);
    }
}
