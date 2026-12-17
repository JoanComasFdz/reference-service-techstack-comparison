using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// A request to monitor a process, handed from <see cref="ProcessMonitor.StartMonitoringAsync"/>
/// to the sampling loop.
/// </summary>
/// <param name="ProcessId">The process to monitor.</param>
/// <param name="ReportProgress">Receives what happens while monitoring.</param>
internal sealed record MonitoringRequest(
    ProcessId ProcessId,
    Action<ProcessMonitorProgress> ReportProgress);
