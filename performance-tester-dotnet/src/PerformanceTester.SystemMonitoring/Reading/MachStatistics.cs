using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// Reads the CPU counters and the memory usage from macOS's host statistics (<c>Mach/MachHost</c>), as
/// <see cref="ProcStat"/> and <see cref="ProcMeminfo"/> read them from <c>/proc</c> on Linux.
/// </summary>
internal static class MachStatistics
{
    /// <summary>The values of <c>host_cpu_load_info</c>: CPU_STATE_MAX, the user, system, idle and nice ticks.</summary>
    public const int CpuTicksCount = 4;

    /// <summary>
    /// The 32-bit values of <c>vm_statistics64</c>, <c>HOST_VM_INFO64_COUNT</c>: four page counts, nine 64-bit
    /// counters, then more.
    /// </summary>
    public const int VmStatisticsCount = 38;

    private const int UserTicks = 0;
    private const int SystemTicks = 1;
    private const int IdleTicks = 2;
    private const int NiceTicks = 3;

    // Indexes of the page counts in vm_statistics64, counted in 32-bit values: free_count, active_count,
    // inactive_count and wire_count come first.
    private const int FreePages = 0;
    private const int InactivePages = 2;

    private const long BytesPerKilobyte = 1024;

    /// <summary>
    /// The counters from the ticks: all of them for the total, the idle ones for idle, as <see cref="ProcStat"/> counts
    /// <c>/proc/stat</c>'s. Each tick count is an unsigned 32-bit number. Fails when there are fewer than four.
    /// </summary>
    public static Result<CpuCounters, string> Cpu(IReadOnlyList<int> ticks)
    {
        if (ticks.Count < CpuTicksCount)
        {
            return new Result<CpuCounters, string>.Failure($"host_cpu_load_info has {ticks.Count} values, not {CpuTicksCount}");
        }

        var user = Unsigned(ticks[UserTicks]);
        var system = Unsigned(ticks[SystemTicks]);
        var idle = Unsigned(ticks[IdleTicks]);
        var nice = Unsigned(ticks[NiceTicks]);
        var total = user + system + idle + nice;
        var counters = new CpuCounters(total, idle);
        return new Result<CpuCounters, string>.Success(counters);
    }

    /// <summary>
    /// The usage of <paramref name="totalBytes"/> of memory, of which the free and the inactive pages of
    /// <paramref name="vmStatistics"/> are available, as Python's psutil computes it on macOS. Fails when the total
    /// or the page size isn't positive, or the page counts are missing.
    /// </summary>
    public static Result<MemoryUsage, string> Memory(long totalBytes, long pageSize, IReadOnlyList<int> vmStatistics)
    {
        if (totalBytes <= 0 || pageSize <= 0)
        {
            return new Result<MemoryUsage, string>.Failure($"Unexpected memory size {totalBytes} or page size {pageSize}");
        }

        if (vmStatistics.Count <= InactivePages)
        {
            return new Result<MemoryUsage, string>.Failure($"vm_statistics64 has {vmStatistics.Count} values");
        }

        var free = Unsigned(vmStatistics[FreePages]);
        var inactive = Unsigned(vmStatistics[InactivePages]);
        var availableBytes = (free + inactive) * pageSize;
        var totalKb = totalBytes / BytesPerKilobyte;
        var availableKb = Math.Min(availableBytes / BytesPerKilobyte, totalKb);
        var usage = MemoryUsage.FromKilobytes(totalKb, availableKb);
        return new Result<MemoryUsage, string>.Success(usage);
    }

    // natural_t is unsigned: a count above 2^31 comes back negative from the int buffer.
    private static long Unsigned(int value) => (uint)value;
}
