namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// The CPU time a process had used at a given moment.
/// </summary>
/// <param name="CpuTime">Total processor time used by the process so far.</param>
/// <param name="Timestamp">When the CPU time was read (UTC).</param>
internal sealed record CpuSample(TimeSpan CpuTime, DateTimeOffset Timestamp);
