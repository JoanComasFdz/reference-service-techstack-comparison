namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// When a phase started and ended (UTC).
/// </summary>
internal sealed record PhaseWindow(DateTime Start, DateTime End);
