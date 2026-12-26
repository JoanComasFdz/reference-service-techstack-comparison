using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

public abstract record FolderPath
{
    public string Value { get; }
    protected FolderPath(string value) => Value = value;

    // Sealed: a derived record would otherwise print itself as "Name { Value = … }".

    public sealed override string ToString() => Value;

    protected static Result<T, string> Parse<T>(string value, string displayName, Func<string, T> factory)
        where T : FolderPath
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
