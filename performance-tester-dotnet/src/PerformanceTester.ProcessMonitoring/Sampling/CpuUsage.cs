namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// CPU usage of a single process between two readings.
/// </summary>
/// <remarks>
/// <para>
/// The percentage compares the CPU time the process used with the wall-clock time that passed:
/// (CPU time delta / elapsed time delta) * 100. It is not normalized by core count, matching
/// Python psutil: 100% is one full core, 400% is all four cores of a four-core machine.
/// </para>
/// <para>
/// Docker container CPU is calculated differently, against system CPU time, to match Docker's
/// cgroup accounting. See the DockerMonitoring slice.
/// </para>
/// </remarks>
internal static class CpuUsage
{
    /// <summary>
    /// Calculates the CPU percentage used between <paramref name="previous"/> and <paramref name="current"/>,
    /// between 0 and <paramref name="processorCount"/> * 100. Returns 0 when no time has passed.
    /// </summary>
    public static double CalculatePercent(CpuSample previous, CpuSample current, int processorCount)
    {
        var elapsedMilliseconds = (current.Timestamp - previous.Timestamp).TotalMilliseconds;
        if (elapsedMilliseconds <= 0)
        {
            return 0.0;
        }

        var cpuMilliseconds = (current.CpuTime - previous.CpuTime).TotalMilliseconds;
        var percent = cpuMilliseconds / elapsedMilliseconds * 100.0;

        return Math.Clamp(percent, 0.0, processorCount * 100.0);
    }
}
