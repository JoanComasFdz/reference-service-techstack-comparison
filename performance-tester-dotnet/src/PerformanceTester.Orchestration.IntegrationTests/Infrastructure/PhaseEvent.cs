namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// The kind of phase report a test expects: <see cref="TestRunProgress.PhaseStarted"/>,
/// <see cref="TestRunProgress.PhaseCompleted"/> or <see cref="TestRunProgress.PhaseFailed"/>.
/// </summary>
public enum PhaseEvent
{
    Started,
    Completed,
    Failed,
}
