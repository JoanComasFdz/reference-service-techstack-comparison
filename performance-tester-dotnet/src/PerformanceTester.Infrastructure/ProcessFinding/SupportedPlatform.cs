using Dunet;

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

    /// <summary>macOS: <c>lsof</c>, which it ships (it has no <c>ss</c>).</summary>
    public partial record MacOS;
}
