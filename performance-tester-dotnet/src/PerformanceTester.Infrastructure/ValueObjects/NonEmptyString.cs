using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for non-empty string types.
/// Derived types inherit validation and trimming via <see cref="Create{T}"/>.
/// </summary>
public record NonEmptyString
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
    /// Shared check for derived value objects' <c>Parse</c>. Same rule as <c>Create</c>, which stays until every
    /// slice has moved to <c>Parse</c> (step 7 of the functional architecture plan).
    /// </summary>
    protected static Result<T, string> Parse<T>(string value, string displayName, Func<string, T> factory)
        where T : NonEmptyString => Create(value, displayName, factory);

    /// <summary>
    /// Creates a derived <typeparamref name="T"/> from a raw string.
    /// Returns Failure if the value is null, empty, or whitespace.
    /// </summary>
    protected static Result<T, string> Create<T>(string value, string displayName, Func<string, T> factory)
        where T : NonEmptyString => !string.IsNullOrWhiteSpace(value)
            ? new Result<T, string>.Success(factory(value.Trim()))
            : new Result<T, string>.Failure($"{displayName} cannot be empty");
}
