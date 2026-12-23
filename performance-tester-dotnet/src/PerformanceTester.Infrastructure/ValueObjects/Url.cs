using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Base value object for validated absolute URLs.
/// Derived types inherit validation via <see cref="Parse{T}"/>.
/// </summary>
public abstract record Url
{
    /// <summary>The validated absolute URL string.</summary>
    public string Value { get; }

    /// <summary>Initializes a new instance with the given URL value.</summary>
    protected Url(string value) => Value = value;

    /// <inheritdoc/>
    // Sealed: a derived record would otherwise print itself as "Name { Value = … }".
    public sealed override string ToString() => Value;

    /// <summary>
    /// The check shared by derived value objects' <c>Parse</c>: fails when the value is empty or not a well-formed
    /// absolute URI; trims it otherwise.
    /// </summary>
    protected static Result<T, string> Parse<T>(string value, string displayName, Func<string, T> factory)
        where T : Url
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new Result<T, string>.Failure($"{displayName} cannot be empty");
        }

        var trimmed = value.Trim();
        if (!Uri.IsWellFormedUriString(trimmed, UriKind.Absolute))
        {
            return new Result<T, string>.Failure($"{displayName} is not a valid absolute URL: '{trimmed}'");
        }

        var parsed = factory(trimmed);
        return new Result<T, string>.Success(parsed);
    }
}
