namespace PerformanceTester.Reporting;

/// <summary>
/// The service's CPU in the event test, the read API test and the write API test, from the CPU time its process used
/// between the start and the end of each (<see cref="ConsumeResults.CpuSeconds"/>, <see cref="ApiResults.CpuSeconds"/>):
/// exact, not estimated from samples. Each value is null when there is nothing to divide by, or the report has no CPU time.
/// </summary>
public sealed record CpuPerWork
{
    /// <summary>The event test's CPU time over its duration, in percent (100 % is one core).</summary>
    public double? EventsPercent { get; init; }

    /// <summary>The read API test's CPU time over its duration, in percent (100 % is one core).</summary>
    public double? ApiPercent { get; init; }

    /// <summary>The event test's CPU time per event, in milliseconds.</summary>
    public double? MsPerEvent { get; init; }

    /// <summary>
    /// How far <see cref="MsPerEvent"/> could be off from the run's own noise: the same share of it as the margin of
    /// the mean of the CPU samples taken during the event test. Null when it can't be estimated (too few samples, or
    /// too few independent ones), or there is no <see cref="MsPerEvent"/>.
    /// </summary>
    public double? MsPerEventMargin { get; init; }

    /// <summary>The read API test's CPU time per successful request, in milliseconds.</summary>
    public double? MsPerCall { get; init; }

    /// <summary>The margin of <see cref="MsPerCall"/>, as <see cref="MsPerEventMargin"/>.</summary>
    public double? MsPerCallMargin { get; init; }

    /// <summary>
    /// The write API test's CPU time over its duration, in percent (100 % is one core); null in a run without a write
    /// test.
    /// </summary>
    public double? WriteApiPercent { get; init; }

    /// <summary>The write API test's CPU time per successful request, in milliseconds; null in a run without a write test.</summary>
    public double? MsPerWrite { get; init; }

    /// <summary>The margin of <see cref="MsPerWrite"/>, as <see cref="MsPerEventMargin"/>.</summary>
    public double? MsPerWriteMargin { get; init; }
}
