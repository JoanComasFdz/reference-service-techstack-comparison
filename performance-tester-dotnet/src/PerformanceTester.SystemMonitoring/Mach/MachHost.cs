using System.Runtime.InteropServices;
using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Mach;

/// <summary>
/// The macOS kernel's host statistics, where the system's CPU and memory come from on macOS, which has no
/// <c>/proc</c>: <c>host_statistics</c> (CPU ticks), <c>host_statistics64</c> (memory pages) and
/// <c>sysctlbyname("hw.memsize")</c>, in libSystem. Calls the operating system: shell code;
/// <see cref="MachStatistics"/> decides what the numbers say.
/// </summary>
internal static class MachHost
{
    private const string LibSystem = "/usr/lib/libSystem.B.dylib";
    private const int KernSuccess = 0;
    private const int HostCpuLoadInfo = 3; // HOST_CPU_LOAD_INFO
    private const int HostVmInfo64 = 4; // HOST_VM_INFO64

    // A C string: the name, then a terminating NUL.
    private static readonly byte[] MemorySizeName = "hw.memsize\0"u8.ToArray();

    // The host's port: asked for once, as every call of mach_host_self adds a reference to it.
    private static readonly Lazy<uint> Host = new(mach_host_self);

    /// <summary>The <c>host_cpu_load_info</c> ticks since boot, summed over the processors.</summary>
    public static Result<int[], string> CpuTicks() => Statistics(host_statistics, HostCpuLoadInfo, MachStatistics.CpuTicksCount, "host_statistics(HOST_CPU_LOAD_INFO)");

    /// <summary>The <c>vm_statistics64</c> page counts.</summary>
    public static Result<int[], string> VmStatistics() => Statistics(host_statistics64, HostVmInfo64, MachStatistics.VmStatisticsCount, "host_statistics64(HOST_VM_INFO64)");

    /// <summary>The physical memory, in bytes.</summary>
    public static Result<long, string> MemorySize()
    {
        nint size = sizeof(long);
        var status = sysctlbyname(MemorySizeName, out var bytes, ref size, IntPtr.Zero, 0);
        return status == 0
            ? new Result<long, string>.Success(bytes)
            : new Result<long, string>.Failure($"sysctlbyname(hw.memsize) failed with errno {Marshal.GetLastPInvokeError()}");
    }

    private static Result<int[], string> Statistics(HostStatistics call, int flavor, int count, string description)
    {
        var info = new int[count];
        var filled = count;
        var status = call(Host.Value, flavor, info, ref filled);
        if (status != KernSuccess)
        {
            return new Result<int[], string>.Failure($"{description} returned {status}");
        }

        return filled < count
            ? new Result<int[], string>.Failure($"{description} returned {filled} values, not {count}")
            : new Result<int[], string>.Success(info);
    }

    private delegate int HostStatistics(uint host, int flavor, int[] info, ref int count);

    [DllImport(LibSystem)]
    private static extern uint mach_host_self();

    [DllImport(LibSystem)]
    private static extern int host_statistics(uint host, int flavor, [Out] int[] info, ref int count);

    [DllImport(LibSystem)]
    private static extern int host_statistics64(uint host, int flavor, [Out] int[] info, ref int count);

    [DllImport(LibSystem, SetLastError = true)]
    private static extern int sysctlbyname(byte[] name, out long value, ref nint size, IntPtr newValue, nint newSize);
}
