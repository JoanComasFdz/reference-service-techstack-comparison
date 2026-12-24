using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// Whether Linux runs in WSL, and which version, from the text of <c>/proc/version</c>.
/// </summary>
internal static class WslKernel
{
    /// <summary>The kernel's description.</summary>
    public const string Path = "/proc/version";

    /// <summary>A folder only WSL2 creates.</summary>
    public const string RunWslPath = "/run/WSL";

    /// <summary>The version WSL2 is reported as; under it, the machine's RAM and disks are the Windows host's.</summary>
    public const string Wsl2 = "WSL2";

    /// <summary>The version WSL1 is reported as.</summary>
    public const string Wsl1 = "WSL1";

    /// <summary>
    /// "WSL2" when the kernel names Microsoft or WSL and either says "WSL2" or <see cref="RunWslPath"/> exists; "WSL1"
    /// when it names them without either; none on a kernel that isn't WSL's.
    /// </summary>
    public static Option<string> ReadVersion(string procVersion, bool runWslExists)
    {
        var kernel = procVersion.ToLowerInvariant();
        if (!kernel.Contains("microsoft", StringComparison.Ordinal) && !kernel.Contains("wsl", StringComparison.Ordinal))
        {
            return new Option<string>.None();
        }

        var version = kernel.Contains("wsl2", StringComparison.Ordinal) || runWslExists ? Wsl2 : Wsl1;
        return new Option<string>.Some(version);
    }

    /// <summary>Whether <paramref name="wslVersion"/> is WSL2, so that the RAM and disks are the Windows host's.</summary>
    public static bool IsWsl2(Option<string> wslVersion) =>
        wslVersion.Match(
            some => some.Value == Wsl2,
            none => false);
}
