using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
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
    /// The total of the modules' capacities in GB (GiB), rounded to two decimals, and the first module's speed (when
    /// it is more than 0), type (when its code is known) and manufacturer (cleaned of control characters). Fails when
    /// the output isn't JSON or lists no module.
    /// </summary>
    public static Result<MachineRam, string> Parse(string output)
    {
        var read = PowerShellJson.ParseObjects(output, "memory module", ToMemoryModule);
        return read.Select(modules => ToMachineRam(modules));
    }

    private static MemoryModule ToMemoryModule(JsonElement element)
    {
        var bytes = PowerShellJson.ReadNumber(element, "Capacity");
        var speed = PowerShellJson.ReadNumber(element, "Speed");
        var type = PowerShellJson.ReadNumber(element, "SMBIOSMemoryType");
        var manufacturer = PowerShellJson.ReadText(element, "Manufacturer");
        return new MemoryModule(bytes, speed, type, manufacturer);
    }

    private static MachineRam ToMachineRam(IReadOnlyList<MemoryModule> modules)
    {
        var first = modules[0];
        var totalGb = modules.Sum(module => module.Bytes) / 1024.0 / 1024.0 / 1024.0;
        var speed = first.SpeedMhz > 0 ? string.Create(CultureInfo.InvariantCulture, $"{first.SpeedMhz} MHz") : null;
        var type = MemoryType.FromSmbios(first.SmbiosMemoryType);
        return new MachineRam
        {
            TotalGb = Math.Round(totalGb, 2),
            Speed = speed,
            Type = type.Match<string?>(some => some.Value, none => null),
            Manufacturer = first.Manufacturer.Match<string?>(some => ControlCharacters.Clean(some.Value), none => null),
        };
    }
}
