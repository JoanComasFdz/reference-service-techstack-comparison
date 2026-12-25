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
        var speed = DescribeSpeed(first.SpeedMhz);
        var type = MemoryType.FromSmbios(first.SmbiosMemoryType);
        return new MachineRam
        {
            TotalGb = Math.Round(totalGb, 2),
            Speed = speed,
            Type = type,
            Manufacturer = first.Manufacturer.Select(ControlCharacters.Clean),
        };
    }

    // "5200 MHz"; none when Windows doesn't give it (0).
    private static Option<string> DescribeSpeed(long speedMhz)
    {
        if (speedMhz <= 0)
        {
            return new Option<string>.None();
        }

        var text = string.Create(CultureInfo.InvariantCulture, $"{speedMhz} MHz");
        return new Option<string>.Some(text);
    }
}
