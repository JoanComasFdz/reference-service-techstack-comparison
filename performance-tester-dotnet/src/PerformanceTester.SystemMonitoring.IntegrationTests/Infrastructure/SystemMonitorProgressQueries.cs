namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress a <see cref="SystemMonitor"/> reported, used as wait conditions.
/// </summary>
public static class SystemMonitorProgressQueries
{
    /// <summary>Whether monitoring was reported stopped (always the last event).</summary>
    public static bool HasStopped(IReadOnlyList<SystemMonitorProgress> received) =>
        received.OfType<SystemMonitorProgress.MonitoringStopped>().Any();
}
