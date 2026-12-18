using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// The PowerShell commands that read the Windows host's CPU and memory, and how to read their output. Used on
/// Windows, and from WSL2 to measure the Windows host instead of WSL's own limited view.
/// </summary>
internal static class WindowsQueries
{
    /// <summary>
    /// The CPU load of each processor, one per line. Fast, unlike <c>Get-Counter</c>, which samples for a second.
    /// </summary>
    public const string CpuCommand = "Get-CimInstance Win32_Processor | Select-Object -ExpandProperty LoadPercentage";

    /// <summary>The total and free physical memory, in kilobytes: <c>total,free</c>.</summary>
    public const string MemoryCommand =
        "$os = Get-CimInstance Win32_OperatingSystem; Write-Output \"$($os.TotalVisibleMemorySize),$($os.FreePhysicalMemory)\"";

    /// <summary>The longest wait for the CPU query.</summary>
    public static TimeSpan CpuTimeout { get; } = TimeSpan.FromSeconds(10);

    /// <summary>The longest wait for the memory query, which WMI can be slow to answer.</summary>
    public static TimeSpan MemoryTimeout { get; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The average of the processors' loads, rounded to two decimals. Fails when no line is a number.
    /// </summary>
    public static Result<double, string> ParseCpu(string output)
    {
        char[] lineBreaks = ['\n', '\r'];
        var loads = output.Split(lineBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => double.TryParse(line, NumberStyles.Float, CultureInfo.InvariantCulture, out var load) ? load : double.NaN)
            .Where(load => !double.IsNaN(load))
            .ToList();
        if (loads.Count == 0)
        {
            return new Result<double, string>.Failure($"The Windows CPU query printed no load: '{output.Trim()}'");
        }

        var mean = loads.Average();
        var average = Math.Round(mean, 2);
        return new Result<double, string>.Success(average);
    }

    /// <summary>
    /// The memory usage from <c>total,free</c> in kilobytes. Fails unless there are exactly two numbers and the total
    /// is positive.
    /// </summary>
    public static Result<MemoryUsage, string> ParseMemory(string output)
    {
        char[] separators = [',', '\n', '\r'];
        var parts = output.Trim().Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2
            || !long.TryParse(parts[0], out var totalKb)
            || !long.TryParse(parts[1], out var freeKb)
            || totalKb <= 0)
        {
            return new Result<MemoryUsage, string>.Failure($"The Windows memory query printed '{output.Trim()}', not 'total,free'");
        }

        var usage = MemoryUsage.FromKilobytes(totalKb, freeKb);
        return new Result<MemoryUsage, string>.Success(usage);
    }
}
