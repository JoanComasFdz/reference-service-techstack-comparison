using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The folder a command runs in: an absolute path, such as the folder of the profile that names it. Whether it exists is
/// found out when the command starts.
/// </summary>
public sealed record WorkingFolder : NonEmptyString
{
    private WorkingFolder(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or not an absolute path.</summary>
    public static Result<WorkingFolder, string> Parse(string value) =>
        from folder in Parse(value, "Working folder", v => new WorkingFolder(v))
        from rooted in RequireRooted(folder)
        select rooted;

    private static Result<WorkingFolder, string> RequireRooted(WorkingFolder folder)
    {
        if (!Path.IsPathFullyQualified(folder.Value))
        {
            return new Result<WorkingFolder, string>.Failure($"Working folder must be an absolute path (got: '{folder.Value}')");
        }

        return new Result<WorkingFolder, string>.Success(folder);
    }
}
