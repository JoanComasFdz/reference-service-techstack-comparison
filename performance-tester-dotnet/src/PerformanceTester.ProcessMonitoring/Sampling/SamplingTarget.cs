using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// The facts about the monitored process that stay the same for the whole session.
/// </summary>
/// <param name="ProcessId">The process being monitored.</param>
/// <param name="ServiceName">The service name found in its command line.</param>
/// <param name="CpuCount">Number of processors on this machine, the ceiling for CPU usage.</param>
internal sealed record SamplingTarget(ProcessId ProcessId, ServiceName ServiceName, CpuCount CpuCount);
