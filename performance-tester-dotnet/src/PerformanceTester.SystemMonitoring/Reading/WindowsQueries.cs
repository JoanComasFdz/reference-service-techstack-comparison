using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// The PowerShell script that reads the Windows host's CPU and memory, and how to read its output. Used on
/// Windows, and from WSL2 to measure the Windows host instead of WSL's own limited view.
/// </summary>
internal static class WindowsQueries
{
    /// <summary>
    /// The script <see cref="PowerShellSession"/> runs: for each line it reads, it prints one sample,
    /// <c>loads|total,free</c>: the CPU load of each processor, space-separated, then the total and free physical
    /// memory in kilobytes. A failed query prints <c>error|reason</c> instead. <c>Win32_Processor</c> is fast, unlike
    /// <c>Get-Counter</c>, which samples for a second.
    /// </summary>
    public const string SampleScript = """
        $ErrorActionPreference = 'Stop'
        while ($null -ne [Console]::In.ReadLine()) {
            try {
                $loads = @(Get-CimInstance Win32_Processor | ForEach-Object { $_.LoadPercentage }) -join ' '
                $os = Get-CimInstance Win32_OperatingSystem
                [Console]::Out.WriteLine("$loads|$($os.TotalVisibleMemorySize),$($os.FreePhysicalMemory)")
            } catch {
                [Console]::Out.WriteLine('error|' + ($_.Exception.Message -replace '\s+', ' '))
            }
        }
        """;

    /// <summary>
    /// The longest wait for a sample, which WMI can be slow to answer. The first one also starts PowerShell.
    /// </summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The CPU load and the memory usage from one line of <see cref="SampleScript"/>. Fails on an <c>error</c> line, and
    /// when either part can't be read.
    /// </summary>
    public static Result<(double Load, MemoryUsage Memory), string> ParseSample(string line)
    {
        var parts = line.Split('|', 2);
        if (parts.Length != 2)
        {
            return new Result<(double, MemoryUsage), string>.Failure($"The Windows host query printed '{line.Trim()}', not 'loads|total,free'");
        }

        if (parts[0].Trim() == "error")
        {
            return new Result<(double, MemoryUsage), string>.Failure($"The Windows host query failed: {parts[1].Trim()}");
        }

        return from load in ParseCpu(parts[0])
               from memory in ParseMemory(parts[1])
               select (load, memory);
    }

    /// <summary>
    /// The average of the processors' loads, one per line or space-separated, rounded to two decimals. Fails when
    /// none is a number.
    /// </summary>
    public static Result<double, string> ParseCpu(string output)
    {
        char[] separators = ['\n', '\r', ' '];
        var loads = output.Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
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
