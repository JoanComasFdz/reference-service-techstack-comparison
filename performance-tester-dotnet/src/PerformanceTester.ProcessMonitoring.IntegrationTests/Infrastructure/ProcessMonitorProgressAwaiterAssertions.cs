using Xunit;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the progress collected by a <see cref="ProcessMonitorProgressAwaiter"/>.
/// </summary>
public static class ProcessMonitorProgressAwaiterAssertions
{
    /// <summary>
    /// Asserts that at least <paramref name="minimumCount"/> samples were reported.
    /// </summary>
    public static void AssertSampleCountAtLeast(this ProcessMonitorProgressAwaiter awaiter, int minimumCount)
    {
        var currentCount = awaiter.SampleCount;
        Assert.True(
            currentCount >= minimumCount,
            $"Expected at least {minimumCount} samples, but got {currentCount}");
    }

    /// <summary>
    /// Asserts that <see cref="ProcessMonitorProgress.FirstSampleCollected"/> was reported.
    /// </summary>
    public static void AssertFirstSampleCollectedReceived(this ProcessMonitorProgressAwaiter awaiter)
    {
        var received = awaiter.Received;

        Assert.True(
            received.OfType<ProcessMonitorProgress.FirstSampleCollected>().Any(),
            $"Expected FirstSampleCollected, but it was not received. " +
            $"Received: [{string.Join(", ", received.Select(p => p.GetType().Name))}]");
    }
}
