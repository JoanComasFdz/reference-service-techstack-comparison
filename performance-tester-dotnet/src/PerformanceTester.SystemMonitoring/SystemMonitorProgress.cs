using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// What happens while <see cref="SystemMonitor"/> monitors the system, reported to the progress callback passed to
/// <see cref="SystemMonitor.StartMonitoringAsync"/>.
/// </summary>
[Union]
public partial record SystemMonitorProgress
{
    /// <summary>Monitoring was requested.</summary>
    partial record MonitoringRequested;

    /// <summary>The first sample was collected: monitoring works. Reported once, before its SampleCollected.</summary>
    partial record FirstSampleCollected(SampleCount Count);

    /// <summary>A sample was collected.</summary>
    partial record SampleCollected(SampleCount Count);

    /// <summary>The system couldn't be read; monitoring stopped.</summary>
    partial record Failed(string Reason);

    /// <summary>Monitoring stopped, whatever the reason. Always the last event.</summary>
    partial record MonitoringStopped(SampleCount Count);
}
