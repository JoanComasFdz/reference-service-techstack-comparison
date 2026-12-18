using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a valid, non-empty database name.
/// Invalid states are unrepresentable — use <see cref="Parse(string)"/> at parse boundaries.
/// </summary>
public sealed record DatabaseName : NonEmptyString
{
    private DatabaseName(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or whitespace; trims it otherwise.
    /// </summary>
    public static Result<DatabaseName, string> Parse(string value) => Parse(value, "Database name", v => new DatabaseName(v));
}
