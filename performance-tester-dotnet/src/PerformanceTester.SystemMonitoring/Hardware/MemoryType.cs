using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// The memory type ("DDR4", "DDR5", …) from its SMBIOS code, which Windows reports as
/// <c>Win32_PhysicalMemory.SMBIOSMemoryType</c>.
/// </summary>
internal static class MemoryType
{
    private static readonly IReadOnlyDictionary<long, string> Names = new Dictionary<long, string>
    {
        [20] = "DDR",
        [21] = "DDR2",
        [24] = "DDR3",
        [26] = "DDR4",
        [34] = "DDR5",
    };

    /// <summary>The name of <paramref name="smbiosCode"/>; none for a code it doesn't know (0 is "unknown").</summary>
    public static Option<string> FromSmbios(long smbiosCode)
    {
        return Names.TryGetValue(smbiosCode, out var name)
            ? new Option<string>.Some(name)
            : new Option<string>.None();
    }
}
