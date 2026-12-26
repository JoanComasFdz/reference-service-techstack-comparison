using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// The Windows host's RAM from WSL2, from PowerShell's <c>Get-CimInstance Win32_PhysicalMemory</c>: one object per
/// memory module.
/// </summary>
internal static class PhysicalMemory
{
    /// <summary>The query.</summary>
    public const string Command =
        "Get-CimInstance Win32_PhysicalMemory | Select-Object Capacity, Speed, SMBIOSMemoryType, Manufacturer | ConvertTo-Json";

    /// <summary>
    /// The RAM its modules make (<see cref="MemoryModules.ToMachineRam"/>). Fails when the output isn't JSON or lists
    /// no module.
    /// </summary>
    public static Result<MachineRam, string> Parse(string output)
    {
        return from modules in PowerShellJson.ParseObjects(output, "memory module", ToMemoryModule)
               from ram in MemoryModules.ToMachineRam(modules, "PowerShell")
               select ram;
    }

    private static MemoryModule ToMemoryModule(JsonElement element)
    {
        var bytes = PowerShellJson.ReadNumber(element, "Capacity");
        var speed = PowerShellJson.ReadNumber(element, "Speed");
        var type = PowerShellJson.ReadNumber(element, "SMBIOSMemoryType");
        var manufacturer = PowerShellJson.ReadText(element, "Manufacturer");
        return new MemoryModule(bytes, speed, type, manufacturer);
    }
}
