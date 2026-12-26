using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress a <see cref="DockerMonitor"/> reported, used as wait conditions and in
/// assertions.
/// </summary>
public static class DockerMonitorProgressQueries
{
    /// <summary>
    /// The highest sample count reported for <paramref name="containerName"/>; 0 when none was collected.
    /// </summary>
    public static int CountSamples(IReadOnlyList<DockerMonitorProgress> received, ContainerName containerName) =>
        received
            .OfType<DockerMonitorProgress.SampleCollected>()
            .Where(sample => sample.ContainerName.Value == containerName.Value)
            .Select(sample => sample.SampleCount.Value)
            .DefaultIfEmpty(0)
            .Max();

    /// <summary>
    /// Whether at least <paramref name="minimumCount"/> samples were reported for each of <paramref name="first"/> and
    /// <paramref name="second"/>.
    /// </summary>
    public static bool HasSamplesOfBoth(
        IReadOnlyList<DockerMonitorProgress> received,
        ContainerName first,
        ContainerName second,
        int minimumCount)
    {
        var firstCount = CountSamples(received, first);
        var secondCount = CountSamples(received, second);
        return firstCount >= minimumCount && secondCount >= minimumCount;
    }

    /// <summary>
    /// Whether progress of type <typeparamref name="TProgress"/> was reported for <paramref name="containerName"/>.
    /// </summary>
    public static bool HasReported<TProgress>(IReadOnlyList<DockerMonitorProgress> received, ContainerName containerName)
        where TProgress : DockerMonitorProgress =>
        received
            .OfType<TProgress>()
            .Any(progress => ReadContainerName(progress) == containerName.Value);

    private static string ReadContainerName(DockerMonitorProgress progress) =>
        progress.Match(
            monitoringRequested => monitoringRequested.ContainerName.Value,
            connecting => connecting.ContainerName.Value,
            connected => connected.ContainerName.Value,
            sampleCollected => sampleCollected.ContainerName.Value,
            disconnected => disconnected.ContainerName.Value,
            failed => failed.ContainerName.Value,
            monitoringCompleted => monitoringCompleted.ContainerName.Value);
}
