using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Tests.Monitoring;

public sealed class ReconnectPolicyTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void CanRetry_ShouldAllowUpToMaxAttemptsFailures(int failures, bool expected)
    {
        var failed = AttemptCount.Parse(failures).OrThrow();
        var canRetry = ReconnectPolicy.CanRetry(failed);
        Assert.Equal(expected, canRetry);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(8, 16)]
    [InlineData(16, 30)]
    [InlineData(30, 30)]
    public void CalculateNextBackoff_ShouldDoubleUpToTheMaximum(int currentSeconds, int expectedSeconds)
    {
        var current = TimeSpan.FromSeconds(currentSeconds);
        var expected = TimeSpan.FromSeconds(expectedSeconds);

        var next = ReconnectPolicy.CalculateNextBackoff(current);
        Assert.Equal(expected, next);
    }
}
