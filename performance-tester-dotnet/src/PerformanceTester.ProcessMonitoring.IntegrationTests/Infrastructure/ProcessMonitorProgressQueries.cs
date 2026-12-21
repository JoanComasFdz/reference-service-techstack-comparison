namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress a <see cref="ProcessMonitor"/> reported, used as wait conditions
/// and in assertions.
/// </summary>
public static class ProcessMonitorProgressQueries
{
    /// <summary>
    /// The highest sample count reported so far; 0 when no sample was collected.
    /// </summary>
    public static int CountSamples(IReadOnlyList<ProcessMonitorProgress> received) =>
        received
            .Select(progress => progress.Match(
                monitoringRequested => 0,
                firstSampleCollected => firstSampleCollected.SampleCount.Value,
                sampleCollected => sampleCollected.SampleCount.Value,
                processNotFound => 0,
                processExited => 0,
                monitoringStopped => 0))
            .DefaultIfEmpty(0)
            .Max();

    /// <summary>
    /// Whether <see cref="ProcessMonitorProgress.FirstSampleCollected"/> was reported.
    /// </summary>
    public static bool HasFirstSample(IReadOnlyList<ProcessMonitorProgress> received) =>
        received.OfType<ProcessMonitorProgress.FirstSampleCollected>().Any();

    /// <summary>
    /// Whether <see cref="ProcessMonitorProgress.ProcessNotFound"/> was reported.
    /// </summary>
    public static bool HasProcessNotFound(IReadOnlyList<ProcessMonitorProgress> received) =>
        received.OfType<ProcessMonitorProgress.ProcessNotFound>().Any();

    /// <summary>
    /// Whether <see cref="ProcessMonitorProgress.MonitoringStopped"/> was reported: the recording's loop ended.
    /// </summary>
    public static bool HasStopped(IReadOnlyList<ProcessMonitorProgress> received) =>
        received.OfType<ProcessMonitorProgress.MonitoringStopped>().Any();
}
