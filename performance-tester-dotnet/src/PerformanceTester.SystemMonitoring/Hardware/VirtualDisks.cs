namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// Which disks are virtual (a hypervisor's, such as WSL2's or Hyper-V's), so the report leaves them out on every path.
/// </summary>
internal static class VirtualDisks
{
    /// <summary>Whether a disk named <paramref name="name"/> is virtual: its name has "Virtual" in it.</summary>
    public static bool IsVirtual(string name) => name.Contains("Virtual", StringComparison.OrdinalIgnoreCase);
}
