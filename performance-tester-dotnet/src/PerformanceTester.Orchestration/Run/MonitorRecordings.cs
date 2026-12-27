using PerformanceTester.DockerMonitoring;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// The monitors' recordings of one run, as the event test starts them: stopped together, after the write API test,
/// or, when the run ends some other way, disposed.
/// </summary>
/// <remarks>The run's working memory for its recordings, owned by the Orchestrator and passed explicitly.</remarks>
internal sealed class MonitorRecordings : IAsyncDisposable
{
    private Option<Recording<IReadOnlyList<ProcessMetrics>>> _process = new Option<Recording<IReadOnlyList<ProcessMetrics>>>.None();
    private Option<Recording<IReadOnlyList<SystemMetrics>>> _system = new Option<Recording<IReadOnlyList<SystemMetrics>>>.None();
    private Option<Recording<IReadOnlyList<DockerMetrics>>> _docker = new Option<Recording<IReadOnlyList<DockerMetrics>>>.None();

    /// <summary>Why a monitor stopped on its own: give its progress to <see cref="MonitorStops.Report(ProcessMonitorProgress)"/>.</summary>
    public MonitorStops Stops { get; } = new();

    /// <summary>Keeps the process monitor's recording.</summary>
    public void Add(Recording<IReadOnlyList<ProcessMetrics>> process)
    {
        _process = new Option<Recording<IReadOnlyList<ProcessMetrics>>>.Some(process);
    }

    /// <summary>Keeps the system monitor's recording.</summary>
    public void Add(Recording<IReadOnlyList<SystemMetrics>> system)
    {
        _system = new Option<Recording<IReadOnlyList<SystemMetrics>>>.Some(system);
    }

    /// <summary>Keeps the Docker monitor's recording.</summary>
    public void Add(Recording<IReadOnlyList<DockerMetrics>> docker)
    {
        _docker = new Option<Recording<IReadOnlyList<DockerMetrics>>>.Some(docker);
    }

    /// <summary>
    /// Stops every recording and returns what each recorded, why any stopped on its own, and when the last one stopped;
    /// one that never started recorded nothing.
    /// </summary>
    public async Task<MonitorSamples> StopAsync()
    {
        var process = await StopAsync(_process);
        var system = await StopAsync(_system);
        var docker = await StopAsync(_docker);
        var stoppedAt = RunClock.UtcNow.UtcDateTime;
        return new MonitorSamples(process, system, docker, Stops, stoppedAt);
    }

    /// <summary>Stops every recording that still runs, without its samples.</summary>
    public async ValueTask DisposeAsync()
    {
        await DisposeAsync(_process);
        await DisposeAsync(_system);
        await DisposeAsync(_docker);
    }

    private static Task<IReadOnlyList<T>> StopAsync<T>(Option<Recording<IReadOnlyList<T>>> recording) =>
        recording.Match(
            some => some.Value.StopAsync(),
            none => Task.FromResult<IReadOnlyList<T>>([]));

    private static Task DisposeAsync<T>(Option<Recording<T>> recording) =>
        recording.Match(
            some => some.Value.DisposeAsync().AsTask(),
            none => Task.CompletedTask);
}
