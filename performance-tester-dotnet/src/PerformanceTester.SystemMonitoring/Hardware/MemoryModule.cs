using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// A memory module as <c>Win32_PhysicalMemory</c> describes it, whether WMI or PowerShell read it.
/// </summary>
/// <param name="Bytes">Its capacity; 0 when it isn't given.</param>
/// <param name="SpeedMhz">Its speed; 0 when it isn't given.</param>
/// <param name="SmbiosMemoryType">Its SMBIOS type code (26 is DDR4, 34 DDR5); 0 when it isn't given.</param>
/// <param name="Manufacturer">Its manufacturer, as Windows has it (often with trailing spaces).</param>
internal sealed record MemoryModule(long Bytes, long SpeedMhz, long SmbiosMemoryType, Option<string> Manufacturer);
