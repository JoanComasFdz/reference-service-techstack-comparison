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
}
