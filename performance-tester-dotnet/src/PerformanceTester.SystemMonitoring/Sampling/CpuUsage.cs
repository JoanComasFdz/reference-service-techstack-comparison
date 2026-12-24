using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// System-wide CPU usage between two readings of the counters.
/// </summary>
internal static class CpuUsage
{
    /// <summary>
    /// The share of CPU time that wasn't idle between <paramref name="previous"/> and <paramref name="current"/>, as a
    /// percentage from 0 to 100 (100 is every core busy). 0 when no time passed.
    /// </summary>
    public static double CalculateBetween(CpuCounters previous, CpuCounters current)
    {
        var totalDelta = current.Total - previous.Total;
        if (totalDelta <= 0)
        {
            return 0.0;
        }

        var idleDelta = current.Idle - previous.Idle;
        var percent = 100.0 * (totalDelta - idleDelta) / totalDelta;
        return Math.Clamp(percent, 0.0, 100.0);
    }
}
