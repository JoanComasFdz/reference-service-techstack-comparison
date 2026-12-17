using Dunet;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ProcessFinding;

/// <summary>
/// The operating systems whose listening processes can be found.
/// </summary>
[Union]
internal partial record SupportedPlatform
{
    /// <summary>Windows: PowerShell's <c>Get-NetTCPConnection</c>.</summary>
    public partial record Windows;

    /// <summary>Linux: <c>lsof</c>, then <c>ss</c>.</summary>
    public partial record Linux;

    /// <summary>
    /// The platform the runtime reports: <paramref name="isLinux"/> and <paramref name="isWindows"/> come from
    /// <c>RuntimeInformation.IsOSPlatform</c>. Fails for any other platform, naming it with
    /// <paramref name="osDescription"/>.
    /// </summary>
    public static Result<SupportedPlatform, string> Of(bool isLinux, bool isWindows, string osDescription)
    {
        if (isLinux)
        {
            return new Result<SupportedPlatform, string>.Success(new Linux());
        }

        if (isWindows)
        {
            return new Result<SupportedPlatform, string>.Success(new Windows());
        }

        return new Result<SupportedPlatform, string>.Failure(
            $"Platform {osDescription} is not supported. Only Linux and Windows are supported.");
    }
}
