namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// The CPU time counters from <c>/proc/stat</c>, in jiffies since boot: a CPU percentage is the change between two
/// readings.
/// </summary>
/// <param name="Total">All CPU time: user, nice, system, idle, iowait, irq, softirq and steal.</param>
/// <param name="Idle">Idle CPU time: idle and iowait.</param>
internal sealed record CpuCounters(long Total, long Idle);
