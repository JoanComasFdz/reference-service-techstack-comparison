using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Tests.Reading;

public sealed class MachStatisticsTests
{
    private const long PageSize = 16384;
    private const long SixteenGb = 16L * 1024 * 1024 * 1024;

    // vm_statistics64 as 38 32-bit values: free_count, active_count, inactive_count, wire_count first.
    private static int[] VmStatistics(int free, int inactive)
    {
        var values = new int[MachStatistics.VmStatisticsCount];
        values[0] = free;
        values[1] = 300_000;
        values[2] = inactive;
        values[3] = 150_000;
        return values;
    }

    [Fact]
    public void Cpu_ShouldCountEveryTickAndTheIdleOnes()
    {
        int[] ticks = [1000, 500, 8000, 100];
        var expected = new CpuCounters(9600, 8000);

        var counters = MachStatistics.Cpu(ticks).OrThrow();
        Assert.Equal(expected, counters);
    }

    [Fact]
    public void Cpu_ShouldReadTheTicksAsUnsigned()
    {
        // 3_000_000_000 ticks don't fit in an int: the buffer holds them as a negative number.
        int[] ticks = [unchecked((int)3_000_000_000u), 0, 1, 0];
        var expected = new CpuCounters(3_000_000_001, 1);

        var counters = MachStatistics.Cpu(ticks).OrThrow();
        Assert.Equal(expected, counters);
    }

    [Fact]
    public void Cpu_WithFewerThanFourTicks_ShouldFail()
    {
        int[] ticks = [1, 2, 3];

        var parsed = MachStatistics.Cpu(ticks);
        Assert.IsType<Result<CpuCounters, string>.Failure>(parsed);
    }

    [Fact]
    public void Memory_ShouldCountTheFreeAndInactivePagesAsAvailable()
    {
        // 16 GiB; 262 144 free and inactive pages of 16 KiB are 4 GiB available, so 12 GiB used.
        var vm = VmStatistics(free: 131_072, inactive: 131_072);
        var expected = new MemoryUsage(16384.0, 12288.0, 75.0);

        var memory = MachStatistics.Memory(SixteenGb, PageSize, vm).OrThrow();
        Assert.Equal(expected, memory);
    }

    [Fact]
    public void Memory_ShouldNeverCountMoreAvailableThanTheTotal()
    {
        var vm = VmStatistics(free: 2_000_000, inactive: 0);
        var expected = new MemoryUsage(16384.0, 0.0, 0.0);

        var memory = MachStatistics.Memory(SixteenGb, PageSize, vm).OrThrow();
        Assert.Equal(expected, memory);
    }

    [Theory]
    [InlineData(0, PageSize)]
    [InlineData(SixteenGb, 0)]
    public void Memory_WithoutAPositiveTotalOrPageSize_ShouldFail(long totalBytes, long pageSize)
    {
        var vm = VmStatistics(free: 1, inactive: 1);

        var parsed = MachStatistics.Memory(totalBytes, pageSize, vm);
        Assert.IsType<Result<MemoryUsage, string>.Failure>(parsed);
    }

    [Fact]
    public void Memory_WithoutThePageCounts_ShouldFail()
    {
        int[] vm = [1, 2];

        var parsed = MachStatistics.Memory(SixteenGb, PageSize, vm);
        Assert.IsType<Result<MemoryUsage, string>.Failure>(parsed);
    }
}
