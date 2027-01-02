using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The file a launched service's output, and its build steps', is written to: an absolute path. Its folder is created
/// when the file is.
/// </summary>
public sealed record ServiceLogFile : NonEmptyString
{
    private ServiceLogFile(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or not an absolute path.</summary>
    public static Result<ServiceLogFile, string> Parse(string value) =>
        from file in Parse(value, "Service log file", v => new ServiceLogFile(v))
        from rooted in RequireRooted(file)
        select rooted;

    private static Result<ServiceLogFile, string> RequireRooted(ServiceLogFile file)
    {
        if (!Path.IsPathFullyQualified(file.Value))
        {
            return new Result<ServiceLogFile, string>.Failure($"Service log file must be an absolute path (got: '{file.Value}')");
        }

        return new Result<ServiceLogFile, string>.Success(file);
    }
}
