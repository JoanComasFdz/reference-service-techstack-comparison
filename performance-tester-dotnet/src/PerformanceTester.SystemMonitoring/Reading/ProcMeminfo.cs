using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// Reads the memory usage from the text of <c>/proc/meminfo</c>.
/// </summary>
internal static class ProcMeminfo
{
    /// <summary>The file's path.</summary>
    public const string Path = "/proc/meminfo";

    /// <summary>
    /// The usage from <c>MemTotal</c> and <c>MemAvailable</c> (as Python's psutil computes it), or <c>MemFree</c> on
    /// kernels without <c>MemAvailable</c>. Fails when <c>MemTotal</c> is missing or zero.
    /// </summary>
    public static Result<MemoryUsage, string> Parse(string text)
    {
        var kilobytes = text.Split('\n')
            .Select(line => line.Split(':', 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => (Key: parts[0].Trim(), Value: FirstNumber(parts[1])))
            .Where(field => field.Value >= 0)
            .GroupBy(field => field.Key)
            .ToDictionary(group => group.Key, group => group.First().Value);
        if (!kilobytes.TryGetValue("MemTotal", out var totalKb) || totalKb <= 0)
        {
            return new Result<MemoryUsage, string>.Failure($"{Path} has no positive MemTotal");
        }

        var freeKb = kilobytes.GetValueOrDefault("MemFree", 0);
        var availableKb = kilobytes.GetValueOrDefault("MemAvailable", freeKb);
        var usage = MemoryUsage.FromKilobytes(totalKb, availableKb);
        return new Result<MemoryUsage, string>.Success(usage);
    }

    // "   32768000 kB" → 32768000; -1 when the value isn't a number.
    private static long FirstNumber(string value)
    {
        var first = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        return long.TryParse(first, out var number) ? number : -1;
    }
}
