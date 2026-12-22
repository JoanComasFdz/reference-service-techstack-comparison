namespace PerformanceTester.Reporting;

/// <summary>
/// How completely one monitor (the service's process, the machine, a container) sampled the run's measured window:
/// how many samples it took inside it, the longest stretch of the window without a sample, and why it stopped, when it
/// stopped on its own.
/// </summary>
public sealed record MonitorCoverage
{
    /// <summary>The samples taken inside the measured window.</summary>
    public required int Samples { get; init; }

    /// <summary>
    /// The longest stretch of the measured window without a sample, in seconds: between two samples, or between either
    /// end of the window and the sample nearest it. The whole window when the monitor took no sample in it.
    /// </summary>
    public required double LargestGapSeconds { get; init; }

    /// <summary>
    /// Why the monitor stopped before it was stopped ("the process exited"); null when it sampled until the end of
    /// the run.
    /// </summary>
    public string? StopReason { get; init; }
}
