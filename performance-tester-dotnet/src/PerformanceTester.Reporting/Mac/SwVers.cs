using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.Reporting.Mac;

/// <summary>
/// The macOS release from <c>sw_vers -productVersion</c>, which prints its version ("15.2").
/// </summary>
internal static class SwVers
{
    /// <summary>The command.</summary>
    public const string FileName = "sw_vers";

    /// <summary>The product version only.</summary>
    public const string Arguments = "-productVersion";

    /// <summary>The longest wait for it.</summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(5);

    /// <summary>"macOS 15.2", cleaned of control characters. Fails when nothing was printed.</summary>
    public static Result<string, string> Release(string output)
    {
        var version = ControlCharacters.Clean(output);
        return version.Length == 0
            ? new Result<string, string>.Failure("sw_vers printed no version")
            : new Result<string, string>.Success($"macOS {version}");
    }
}
