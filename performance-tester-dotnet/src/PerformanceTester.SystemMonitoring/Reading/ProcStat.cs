using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// Reads the CPU counters from the text of <c>/proc/stat</c>.
/// </summary>
internal static class ProcStat
{
    /// <summary>The file's path.</summary>
    public const string Path = "/proc/stat";

    /// <summary>
    /// The counters on the aggregate <c>cpu</c> line: <c>cpu user nice system idle iowait irq softirq steal …</c>.
    /// Fails when the line is missing, has fewer than four values, or a value isn't a number.
    /// </summary>
    public static Result<CpuCounters, string> Parse(string text)
    {
        var cpuLine = text.Split('\n').FirstOrDefault(line => line.StartsWith("cpu ", StringComparison.Ordinal));
        if (cpuLine is null)
        {
            return new Result<CpuCounters, string>.Failure($"{Path} has no 'cpu' line");
        }

        // user, nice, system, idle, then iowait, irq, softirq and steal when the kernel reports them.
        var fields = cpuLine.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).ToArray();
        var values = fields.Select(field => long.TryParse(field, out var value) ? value : -1).ToArray();
        if (values.Length < 4 || values.Any(value => value < 0))
        {
            return new Result<CpuCounters, string>.Failure($"{Path} has an unexpected 'cpu' line: {cpuLine.Trim()}");
        }

        var iowait = values.Length > 4 ? values[4] : 0;
        var total = values.Sum();
        var idle = values[3] + iowait;
        var counters = new CpuCounters(total, idle);
        return new Result<CpuCounters, string>.Success(counters);
    }
}
