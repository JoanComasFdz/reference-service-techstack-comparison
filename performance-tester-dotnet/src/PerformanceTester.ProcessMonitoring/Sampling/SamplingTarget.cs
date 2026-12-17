using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// The facts about the monitored process that stay the same for the whole session.
/// </summary>
/// <param name="ProcessId">The process being monitored.</param>
/// <param name="ProcessName">The service name found in its command line.</param>
/// <param name="ProcessorCount">Number of processors on this machine, the ceiling for CPU usage.</param>
internal sealed record SamplingTarget(ProcessId ProcessId, string ProcessName, int ProcessorCount);
