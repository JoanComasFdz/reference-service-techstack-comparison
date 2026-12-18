namespace PerformanceTester.Cli.Output;

/// <summary>
/// The progress bar's lines for each phase of the run. Pure.
/// </summary>
internal static class PhaseProgress
{
    /// <summary>
    /// Creates TestProgress for Setup phase.
    /// </summary>
    public static TestProgress CreateSetupProgress(PhaseStatus status, string? message)
        => new("Setup", PhaseNumber: 1, TotalPhases: 4, status, Message: message);

    /// <summary>
    /// Creates TestProgress for Warmup phase.
    /// </summary>
    public static TestProgress CreateWarmupProgress(PhaseStatus status, string? message)
        => new("Warmup", PhaseNumber: 2, TotalPhases: 4, status, Message: message);

    /// <summary>
    /// Creates TestProgress for Event Processing phase.
    /// </summary>
    public static TestProgress CreateEventProgress(
        PhaseStatus status,
        int currentEvents,
        int totalEvents,
        string? message = null)
        => new(
            "Event Processing",
            PhaseNumber: 3,
            TotalPhases: 4,
            status,
            Current: currentEvents,
            Total: totalEvents,
            Unit: "events",
            Message: message);

    /// <summary>
    /// Creates TestProgress for API Load Testing phase.
    /// </summary>
    public static TestProgress CreateApiProgress(
        PhaseStatus status,
        double elapsedSeconds,
        double totalSeconds,
        int requestCount,
        string? message = null)
        => new(
            "API Load Testing",
            PhaseNumber: 4,
            TotalPhases: 4,
            status,
            Current: elapsedSeconds,
            Total: totalSeconds,
            Unit: "s",
            Message: message ?? $"{requestCount} req");
}
