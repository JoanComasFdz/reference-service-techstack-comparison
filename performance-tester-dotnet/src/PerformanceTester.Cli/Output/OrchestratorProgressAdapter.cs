using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Cli.Output;

/// <summary>
/// Turns the orchestrator's <see cref="TestRunProgress"/> into the progress bar's <see cref="TestProgress"/>. Keeps the
/// last counts, so a phase that completes or fails shows where it got to.
/// </summary>
public sealed class OrchestratorProgressAdapter
{
    private readonly ProgressReporter _progressReporter;
    private readonly EventCount _totalEventCount;
    private readonly ApiDuration _apiDuration;

    private int _currentEventCount;
    private int _apiRequestCount;

    public OrchestratorProgressAdapter(
        ProgressReporter progressReporter,
        EventCount totalEventCount,
        ApiDuration apiDuration)
    {
        _progressReporter = progressReporter ?? throw new ArgumentNullException(nameof(progressReporter));
        _totalEventCount = totalEventCount;
        _apiDuration = apiDuration;
    }

    public void Report(TestRunProgress value)
    {
        var progress = value.Match(
            started => ForPhase(started.Phase, PhaseStatus.InProgress, started.Message),
            consumed => EventsConsumed(consumed),
            counted => ApiRequestsCounted(counted),
            completed => ForPhase(completed.Phase, PhaseStatus.Completed, completed.Message),
            failed => ForPhase(failed.Phase, PhaseStatus.Failed, failed.Message));
        _progressReporter.ReportProgress(progress);
    }

    private TestProgress EventsConsumed(TestRunProgress.EventsConsumed consumed)
    {
        _currentEventCount = consumed.Received.Value;
        return PhaseProgress.CreateEventProgress(PhaseStatus.InProgress, consumed.Received.Value, consumed.Expected.Value);
    }

    private TestProgress ApiRequestsCounted(TestRunProgress.ApiRequestsCounted counted)
    {
        _apiRequestCount = counted.Requests.Value;
        return PhaseProgress.CreateApiProgress(
            PhaseStatus.InProgress,
            counted.Elapsed.TotalSeconds,
            counted.Duration.Value.TotalSeconds,
            counted.Requests.Value);
    }

    private TestProgress ForPhase(TestPhase phase, PhaseStatus status, string message) => phase switch
    {
        TestPhase.Setup => PhaseProgress.CreateSetupProgress(status, message),
        TestPhase.Warmup => PhaseProgress.CreateWarmupProgress(status, message),
        TestPhase.EventTest => PhaseProgress.CreateEventProgress(
            status,
            currentEvents: status == PhaseStatus.Completed ? _totalEventCount.Value : _currentEventCount,
            totalEvents: _totalEventCount.Value,
            message: message),
        TestPhase.ApiTest => PhaseProgress.CreateApiProgress(
            status,
            elapsedSeconds: status == PhaseStatus.Completed ? _apiDuration.Value.TotalSeconds : 0,
            totalSeconds: _apiDuration.Value.TotalSeconds,
            requestCount: _apiRequestCount,
            message: message),
        _ => new TestProgress("Unknown", 0, 4, status, Message: message),
    };
}
