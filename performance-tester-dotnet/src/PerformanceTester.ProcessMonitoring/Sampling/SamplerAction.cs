using System.ComponentModel;
using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// An effect <see cref="Sampler.Decide"/> asks the shell to carry out. Describes the effect; does not perform it.
/// </summary>
[Union]
internal partial record SamplerAction
{
    /// <summary>Store <paramref name="Metrics"/> with the collected samples.</summary>
    partial record RecordSample(ProcessMetrics Metrics);

    /// <summary>Send <paramref name="Progress"/> to the caller's progress callback.</summary>
    partial record Report(ProcessMonitorProgress Progress);

    /// <summary>Release the caller waiting in <see cref="ProcessMonitor.StartMonitoringAsync"/>.</summary>
    partial record SignalFirstSample;

    /// <summary>Log that the process exited.</summary>
    partial record LogProcessExited(ProcessId ProcessId);

    /// <summary>Log that reading the process failed.</summary>
    partial record LogReadFailed(ProcessId ProcessId, Win32Exception Error);
}
