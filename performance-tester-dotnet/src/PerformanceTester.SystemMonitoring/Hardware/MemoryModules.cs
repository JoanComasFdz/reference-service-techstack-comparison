using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// The machine's RAM from its memory modules, the same whether WMI (on Windows) or PowerShell (from WSL2) listed them.
/// </summary>
internal static class MemoryModules
{
    private const double BytesPerGb = 1024.0 * 1024.0 * 1024.0;

    /// <summary>
    /// The total of the modules' capacities in GB (GiB), rounded to two decimals, and the first module's speed
    /// ("4800 MHz"; none when Windows gives 0), type (when its code is known) and manufacturer (cleaned of control
    /// characters). Fails without a module.
    /// </summary>
    /// <param name="modules">The modules, in the order Windows listed them.</param>
    /// <param name="source">Who listed them, for the failure: "WMI", "PowerShell".</param>
    public static Result<MachineRam, string> ToMachineRam(IReadOnlyList<MemoryModule> modules, string source)
    {
        if (modules.Count == 0)
        {
            return new Result<MachineRam, string>.Failure($"{source} listed no memory module");
        }

        var first = modules[0];
        var totalGb = modules.Sum(module => module.Bytes) / BytesPerGb;
        var speed = DescribeSpeed(first.SpeedMhz);
        var type = MemoryType.FromSmbios(first.SmbiosMemoryType);
        var ram = new MachineRam
        {
            TotalGb = Math.Round(totalGb, 2),
            Speed = speed,
            Type = type,
            Manufacturer = first.Manufacturer.Select(ControlCharacters.Clean),
        };
        return new Result<MachineRam, string>.Success(ram);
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
