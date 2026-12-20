namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// A disk as <c>Get-PhysicalDisk</c> describes it. A missing name, media type or bus is empty.
/// </summary>
/// <param name="FriendlyName">Its name, usually the model ("Samsung SSD 990 PRO 2TB").</param>
/// <param name="Bytes">Its size.</param>
/// <param name="MediaType">"SSD", "HDD", "SCM" or "Unspecified".</param>
/// <param name="BusType">"NVMe", "SATA", "USB", …</param>
internal sealed record PhysicalDisk(string FriendlyName, long Bytes, string MediaType, string BusType);
