using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// What happened while monitoring a process. Reported to the callback given to
/// <see cref="ProcessMonitor.StartMonitoringAsync"/>.
/// </summary>
[Union]
public partial record ProcessMonitorProgress
{
    /// <summary>Monitoring was requested; sampling starts on the next tick.</summary>
    partial record MonitoringRequested(ProcessId ProcessId);

    /// <summary>The first sample was collected.</summary>
    partial record FirstSampleCollected(ProcessId ProcessId, SampleCount SampleCount);

    /// <summary>A sample was collected (reported for every sample, the first one included).</summary>
    partial record SampleCollected(ProcessId ProcessId, SampleCount SampleCount);

    /// <summary>No process with this ID exists; nothing was sampled.</summary>
    partial record ProcessNotFound(ProcessId ProcessId);

    /// <summary>The process exited while it was being monitored.</summary>
    partial record ProcessExited(ProcessId ProcessId, SampleCount SampleCount);

    /// <summary>Monitoring stopped, for whatever reason.</summary>
    partial record MonitoringStopped(ProcessId ProcessId, SampleCount SampleCount);
}
