using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// Reads the memory usage, and the machine's RAM, from the text of <c>/proc/meminfo</c>.
/// </summary>
internal static class ProcMeminfo
{
    /// <summary>The file's path.</summary>
    public const string Path = "/proc/meminfo";

    private const double KilobytesPerGigabyte = 1024.0 * 1024.0;

    /// <summary>
    /// The usage from <c>MemTotal</c> and <c>MemAvailable</c>, or <c>MemFree</c> on
    /// kernels without <c>MemAvailable</c>. Fails when <c>MemTotal</c> is missing or zero.
    /// </summary>
    public static Result<MemoryUsage, string> Parse(string text)
    {
        var kilobytes = ParseKilobytes(text);
        if (!kilobytes.TryGetValue("MemTotal", out var totalKb) || totalKb <= 0)
        {
            return FailNoMemTotal<MemoryUsage>();
        }

        var freeKb = kilobytes.GetValueOrDefault("MemFree", 0);
        var availableKb = kilobytes.GetValueOrDefault("MemAvailable", freeKb);
        var usage = MemoryUsage.FromKilobytes(totalKb, availableKb);
        return new Result<MemoryUsage, string>.Success(usage);
    }

    /// <summary>
    /// The machine's RAM from <c>MemTotal</c>, in GB (GiB) rounded to two decimals. The file says nothing about speed,
    /// type or manufacturer. Fails when <c>MemTotal</c> is missing or zero.
    /// </summary>
    public static Result<MachineRam, string> ParseRam(string text)
    {
        var kilobytes = ParseKilobytes(text);
        if (!kilobytes.TryGetValue("MemTotal", out var totalKb) || totalKb <= 0)
        {
            return FailNoMemTotal<MachineRam>();
        }

        var ram = new MachineRam { TotalGb = Math.Round(totalKb / KilobytesPerGigabyte, 2) };
        return new Result<MachineRam, string>.Success(ram);
    }

    // Each "Key:   value kB" line's value, by key; the first one when a key repeats, none that isn't a number.
    private static Dictionary<string, long> ParseKilobytes(string text) =>
        text.Split('\n')
            .Select(line => line.Split(':', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => (Key: parts[0].Trim(), Value: ParseFirstNumber(parts[1])))
            .Where(field => field.Value >= 0)
            .GroupBy(field => field.Key)
            .ToDictionary(group => group.Key, group => group.First().Value);

    private static Result<T, string> FailNoMemTotal<T>() =>
        new Result<T, string>.Failure($"{Path} has no positive MemTotal");

    // "   32768000 kB" → 32768000; -1 when the value isn't a number.
    private static long ParseFirstNumber(string value)
    {
        var first = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return long.TryParse(first, out var number) ? number : -1;
    }
}
