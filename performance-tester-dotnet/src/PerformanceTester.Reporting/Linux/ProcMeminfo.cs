using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Linux;

/// <summary>
/// The RAM from the text of <c>/proc/meminfo</c>, whose lines are <c>Key:   value kB</c>.
/// </summary>
internal static class ProcMeminfo
{
    /// <summary>The file's path.</summary>
    public const string Path = "/proc/meminfo";

    /// <summary>
    /// The RAM's size from <c>MemTotal</c>, in GB (GiB) rounded to two decimals. The file says nothing about speed,
    /// type or manufacturer. Fails when there is no <c>MemTotal</c> line, or its value isn't a number of kB.
    /// </summary>
    public static Result<RamInfo, string> Parse(string text)
    {
        var total = TextLines.Of(text)
            .Where(line => line.StartsWith("MemTotal:", StringComparison.Ordinal))
            .Select(line => line["MemTotal:".Length..].Trim().Replace(" kB", string.Empty, StringComparison.Ordinal).Trim())
            .FirstOrDefault();
        if (total is null)
        {
            return new Result<RamInfo, string>.Failure($"{Path} has no MemTotal line");
        }

        if (!long.TryParse(total, NumberStyles.Integer, CultureInfo.InvariantCulture, out var kilobytes))
        {
            return new Result<RamInfo, string>.Failure($"{Path}'s MemTotal is '{total}', not a number of kB");
        }

        var ram = new RamInfo { TotalGb = Math.Round(kilobytes / 1024.0 / 1024.0, 2) };
        return new Result<RamInfo, string>.Success(ram);
    }
}
