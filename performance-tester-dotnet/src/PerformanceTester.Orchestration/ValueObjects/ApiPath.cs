using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Where an API is on the service, such as <c>/kpi</c>: starts with <c>/</c>, with the query if it has one.
/// </summary>
public sealed record ApiPath
{
    private ApiPath(string value) => Value = value;

    /// <summary>The path.</summary>
    public string Value { get; }

    /// <summary>Parses <paramref name="value"/>. Fails when it doesn't start with <c>/</c> or has a space.</summary>
    public static Result<ApiPath, string> Parse(string value)
    {
        if (!value.StartsWith('/') || value.Any(char.IsWhiteSpace))
        {
            return new Result<ApiPath, string>.Failure($"API path must start with / and have no spaces (got: '{value}')");
        }

        var path = new ApiPath(value);
        return new Result<ApiPath, string>.Success(path);
    }

    /// <inheritdoc/>
    public override string ToString() => Value;
}
