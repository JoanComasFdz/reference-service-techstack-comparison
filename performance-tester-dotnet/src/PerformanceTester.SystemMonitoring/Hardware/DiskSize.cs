namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// Which disks the report lists, by size, and how it writes their size. The rules of the original Python tester.
/// </summary>
internal static class DiskSize
{
    private const double BytesPerGb = 1024.0 * 1024.0 * 1024.0;

    /// <summary>The smallest disk the report lists, in GB (GiB): smaller ones are boot, recovery and USB drives.</summary>
    public const double MinimumGb = 500.0;

    /// <summary>Whether a disk of <paramref name="bytes"/> is large enough to be listed.</summary>
    public static bool IsListed(long bytes) => bytes / BytesPerGb >= MinimumGb;

    /// <summary>
    /// The size with one decimal, in "T" from 1000 GB (GiB) and in "G" below: "1.9T", "931.5G". The same in every
    /// culture.
    /// </summary>
    /// <remarks>
    /// "T" is 1000 GiB, as in the Python tester, so a 2 TB disk (1863 GiB) is "1.9T".
    /// </remarks>
    public static string Format(long bytes)
    {
        var gb = bytes / BytesPerGb;
        return gb >= 1000.0
            ? string.Create(CultureInfo.InvariantCulture, $"{gb / 1000.0:F1}T")
            : string.Create(CultureInfo.InvariantCulture, $"{gb:F1}G");
    }
}
