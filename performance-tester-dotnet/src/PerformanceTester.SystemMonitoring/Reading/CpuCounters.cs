namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// The CPU time counters since boot, in ticks: from <c>/proc/stat</c> on Linux, from the Mach host statistics on macOS.
/// A CPU percentage is the change between two readings.
/// </summary>
/// <param name="Total">
/// All CPU time: user, nice, system, idle, iowait, irq, softirq and steal on Linux; user, system, idle and nice on macOS.
/// </param>
/// <param name="Idle">Idle CPU time: idle and iowait on Linux; idle on macOS.</param>
internal sealed record CpuCounters(long Total, long Idle);
