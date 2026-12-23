using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Cpu;

/// <summary>
/// Whether a phase's CPU time is fine enough to rank: the operating system counts CPU time in steps
/// (<c>ProcessMonitor.CpuTimeResolution</c>), and a reading can be off by two of them.
/// </summary>
internal static class CpuClockSteps
{
    /// <summary>
    /// The fewest steps a phase's CPU time should span: at 100, the two steps it can be off by are 2 % of it.
    /// </summary>
    public const double Minimum = 100;

    /// <summary>
    /// <paramref name="cpuTime"/> as a coarse CPU time when it spans fewer than <see cref="Minimum"/> steps of
    /// <paramref name="resolution"/>; none when it is fine enough.
    /// </summary>
    public static Option<CoarseCpuTime> FindCoarse(TimeSpan cpuTime, TimeSpan resolution)
    {
        var steps = cpuTime / resolution;
        if (steps >= Minimum)
        {
            return new Option<CoarseCpuTime>.None();
        }

        var errorPercent = 2 / steps * 100;
        var coarse = new CoarseCpuTime(steps, errorPercent);
        return new Option<CoarseCpuTime>.Some(coarse);
    }
}
