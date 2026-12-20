namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// The disk type the report shows ("SSD (NVMe)", "HDD", …), from what each platform says about a disk.
/// </summary>
internal static class DiskType
{
    /// <summary>The type when nothing tells it.</summary>
    public const string Unknown = "Unknown";

    /// <summary>
    /// From a Linux device name: <c>nvme*</c> is "NVMe SSD", <c>hd*</c> "HDD", and <c>sd*</c> "SSD/HDD" (the name
    /// can't tell them apart). Anything else is "Unknown".
    /// </summary>
    public static string FromDeviceName(string deviceName)
    {
        if (deviceName.StartsWith("nvme", StringComparison.Ordinal))
        {
            return "NVMe SSD";
        }

        if (deviceName.StartsWith("sd", StringComparison.Ordinal))
        {
            return "SSD/HDD";
        }

        return deviceName.StartsWith("hd", StringComparison.Ordinal) ? "HDD" : Unknown;
    }

    /// <summary>
    /// From <c>Get-PhysicalDisk</c>'s media type ("SSD", "HDD", "SCM"), with the bus when it is NVMe or SATA:
    /// "SSD (NVMe)", "HDD (SATA)". Any other media type, or none, is "Unknown".
    /// </summary>
    public static string FromMediaAndBus(string mediaType, string busType)
    {
        var media = mediaType.ToUpperInvariant() switch
        {
            "SSD" => "SSD",
            "HDD" => "HDD",
            "SCM" => "SCM", // Storage Class Memory
            _ => Unknown,
        };
        if (media == Unknown)
        {
            return Unknown;
        }

        var bus = busType.ToUpperInvariant();
        if (bus.Contains("NVME", StringComparison.Ordinal))
        {
            return $"{media} (NVMe)";
        }

        return bus.Contains("SATA", StringComparison.Ordinal) ? $"{media} (SATA)" : media;
    }

    /// <summary>
    /// From WMI's <c>Win32_DiskDrive.MediaType</c> ("Fixed hard disk media", …): "SSD" when it says SSD or solid
    /// state, "HDD" when it says fixed or hard disk, otherwise "Unknown". Less precise than
    /// <see cref="FromMediaAndBus"/>: Windows reports most SSDs as fixed hard disk media.
    /// </summary>
    public static string FromWmiMediaType(string mediaType)
    {
        var lower = mediaType.ToLowerInvariant();
        if (lower.Contains("ssd", StringComparison.Ordinal) || lower.Contains("solid state", StringComparison.Ordinal))
        {
            return "SSD";
        }

        return lower.Contains("fixed", StringComparison.Ordinal) || lower.Contains("hard disk", StringComparison.Ordinal)
            ? "HDD"
            : Unknown;
    }
}
