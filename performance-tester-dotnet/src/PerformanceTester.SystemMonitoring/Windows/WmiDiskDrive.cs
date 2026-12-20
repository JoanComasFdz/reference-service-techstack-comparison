using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// A disk as WMI's <c>Win32_DiskDrive</c> describes it: the fallback when <c>Get-PhysicalDisk</c> can't be run.
/// </summary>
/// <param name="Model">Its model, as WMI gives it (often with trailing spaces).</param>
/// <param name="Bytes">Its size; 0 when WMI doesn't give it.</param>
/// <param name="MediaType">"Fixed hard disk media", "Removable Media", …</param>
internal sealed record WmiDiskDrive(Option<string> Model, long Bytes, Option<string> MediaType);
