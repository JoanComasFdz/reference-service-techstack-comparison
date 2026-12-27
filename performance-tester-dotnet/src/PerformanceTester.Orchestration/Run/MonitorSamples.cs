using PerformanceTester.DockerMonitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What the monitors recorded from the start of the event test until they were stopped, right after the write API
/// test, each oldest first, and when they stopped.
/// </summary>
/// <param name="Process">The service's process.</param>
/// <param name="System">The whole machine.</param>
/// <param name="Docker">Every monitored container; <see cref="SelectContainer"/> picks one.</param>
/// <param name="Stops">Why a monitor stopped on its own, before it was stopped.</param>
/// <param name="StoppedAt">When every monitor had stopped (<see cref="RunClock"/>): no sample is taken after it.</param>
internal sealed record MonitorSamples(
    IReadOnlyList<ProcessMetrics> Process,
    IReadOnlyList<SystemMetrics> System,
    IReadOnlyList<DockerMetrics> Docker,
    MonitorStops Stops,
    DateTime StoppedAt)
{
    /// <summary>The samples of the container named <paramref name="containerName"/>, oldest first.</summary>
    public IReadOnlyList<DockerMetrics> SelectContainer(ContainerName containerName) =>
        Docker.Where(sample => sample.ContainerName.Value == containerName.Value).ToList();
}
