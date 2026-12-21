using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the progress a <see cref="ProcessMonitor"/> reported to a <see cref="ProgressRecorder{T}"/>.
/// </summary>
public static class ProcessMonitorProgressAssertions
{
    /// <summary>
    /// Asserts that <see cref="ProcessMonitorProgress.FirstSampleCollected"/> was reported.
    /// </summary>
    public static AssertingThat<ProgressRecorder<ProcessMonitorProgress>> HasReportedFirstSample(
        this AssertingThat<ProgressRecorder<ProcessMonitorProgress>> assertingThat)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var hasFirstSample = ProcessMonitorProgressQueries.HasFirstSample(received);
        Assert.True(hasFirstSample, $"Expected FirstSampleCollected, but received: [{string.Join(", ", received)}]");

        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least <paramref name="minimumCount"/> samples were reported.
    /// </summary>
    public static AssertingThat<ProgressRecorder<ProcessMonitorProgress>> HasReportedAtLeastSamples(
        this AssertingThat<ProgressRecorder<ProcessMonitorProgress>> assertingThat,
        int minimumCount)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var count = ProcessMonitorProgressQueries.CountSamples(received);
        Assert.True(count >= minimumCount, $"Expected at least {minimumCount} samples, but got {count}");

        return assertingThat;
    }

    /// <summary>
    /// Asserts that <see cref="ProcessMonitorProgress.ProcessNotFound"/> was reported.
    /// </summary>
    public static AssertingThat<ProgressRecorder<ProcessMonitorProgress>> HasReportedProcessNotFound(
        this AssertingThat<ProgressRecorder<ProcessMonitorProgress>> assertingThat)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var notFound = ProcessMonitorProgressQueries.HasProcessNotFound(received);
        Assert.True(notFound, $"Expected ProcessNotFound, but received: [{string.Join(", ", received)}]");

        return assertingThat;
    }
}
