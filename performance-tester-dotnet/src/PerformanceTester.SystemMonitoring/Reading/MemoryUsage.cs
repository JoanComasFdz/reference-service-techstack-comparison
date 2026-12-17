namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// System memory in use, in megabytes and as a percentage of the total, each rounded to two decimals.
/// </summary>
internal sealed record MemoryUsage(double TotalMb, double UsedMb, double Percent)
{
    private const double KilobytesPerMegabyte = 1024.0;

    /// <summary>
    /// The usage for <paramref name="totalKb"/> kilobytes of which <paramref name="availableKb"/> are available: used is
    /// the difference.
    /// </summary>
    public static MemoryUsage FromKilobytes(long totalKb, long availableKb)
    {
        var usedKb = totalKb - availableKb;
        var totalMb = Math.Round(totalKb / KilobytesPerMegabyte, 2);
        var usedMb = Math.Round(usedKb / KilobytesPerMegabyte, 2);
        var percent = Math.Round(usedKb * 100.0 / totalKb, 2);
        return new MemoryUsage(totalMb, usedMb, percent);
    }
}
