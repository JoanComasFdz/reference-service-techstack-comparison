namespace PerformanceTester.Reporting;

/// <summary>
/// The CPU and memory of one monitored resource (the service, the machine, a container) over the run's measured
/// window. Each is null when the resource gave no sample: not measured, which is not the same as zero.
/// </summary>
public sealed record ResourceUse
{
    /// <summary>CPU, in percent (100 % is one core for a process or a container; the whole machine for the system).</summary>
    public ResourceSummary? Cpu { get; init; }

    /// <summary>Memory, in MiB.</summary>
    public ResourceSummary? Memory { get; init; }
}
