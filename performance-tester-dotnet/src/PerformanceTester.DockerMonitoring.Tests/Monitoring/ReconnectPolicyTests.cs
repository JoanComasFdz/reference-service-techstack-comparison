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
    public void NextBackoff_WithoutJitter_ShouldDoubleUpToTheMaximum(int currentSeconds, int expectedSeconds)
    {
        var current = TimeSpan.FromSeconds(currentSeconds);
        var expected = TimeSpan.FromSeconds(expectedSeconds);

        var next = ReconnectPolicy.NextBackoff(current, TimeSpan.Zero);
        Assert.Equal(expected, next);
    }

    [Fact]
    public void NextBackoff_WithJitter_ShouldAddTheJitterAfterCapping()
    {
        var current = TimeSpan.FromSeconds(20);
        var jitter = TimeSpan.FromMilliseconds(300);
        var expected = ReconnectPolicy.MaxBackoff + jitter;

        var next = ReconnectPolicy.NextBackoff(current, jitter);
        Assert.Equal(expected, next);
    }
}
