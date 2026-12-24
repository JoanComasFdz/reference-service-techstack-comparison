using JoanComasFdz.AssertingThat;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the progress a <see cref="DockerMonitor"/> reported to a <see cref="ProgressRecorder{T}"/>.
/// </summary>
public static class DockerMonitorProgressAssertions
{
    /// <summary>
    /// Asserts that progress of type <typeparamref name="TProgress"/> was reported for <paramref name="containerName"/>.
    /// </summary>
    public static AssertingThat<ProgressRecorder<DockerMonitorProgress>> HasReported<TProgress>(
        this AssertingThat<ProgressRecorder<DockerMonitorProgress>> assertingThat,
        ContainerName containerName)
        where TProgress : DockerMonitorProgress
    {
        var received = assertingThat.InstanceToAssert.Received;
        var reported = DockerMonitorProgressQueries.HasReported<TProgress>(received, containerName);
        Assert.True(reported, $"Expected {typeof(TProgress).Name} for {containerName}, but received: [{string.Join(", ", received)}]");

        return assertingThat;
    }
}
