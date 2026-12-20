using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// A memory module as WMI's <c>Win32_PhysicalMemory</c> describes it, each property but the capacity as text.
/// </summary>
/// <param name="Bytes">Its capacity; 0 when WMI doesn't give it.</param>
/// <param name="Speed">Its speed in MHz.</param>
/// <param name="SmbiosMemoryType">Its SMBIOS type code (26 is DDR4, 34 DDR5).</param>
/// <param name="Manufacturer">Its manufacturer.</param>
internal sealed record WmiMemoryModule(long Bytes, Option<string> Speed, Option<string> SmbiosMemoryType, Option<string> Manufacturer);
