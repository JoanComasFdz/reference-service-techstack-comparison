using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The SQL file that seeds the service's database: an absolute path. Whether it exists, and can be read, is found out
/// when it is read.
/// </summary>
public sealed record SeedFile : NonEmptyString
{
    private SeedFile(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or not an absolute path.</summary>
    public static Result<SeedFile, string> Parse(string value) =>
        from file in Parse(value, "Seed file", v => new SeedFile(v))
        from rooted in RequireRooted(file)
        select rooted;

    private static Result<SeedFile, string> RequireRooted(SeedFile file)
    {
        if (!Path.IsPathFullyQualified(file.Value))
        {
            return new Result<SeedFile, string>.Failure($"Seed file must be an absolute path (got: '{file.Value}')");
        }

        return new Result<SeedFile, string>.Success(file);
    }
}
