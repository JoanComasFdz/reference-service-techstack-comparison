using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Tests.Monitoring;

public sealed class ReconnectPolicyTests
{
    public sealed class CanRetry
    {
        [Theory]
        [InlineData(1, true)]
        [InlineData(10, true)]
        [InlineData(11, false)]
        public void UpToMaxAttemptsFailures_IsAllowed(int failures, bool expected)
        {
            var failed = AttemptCount.Parse(failures).OrThrow();
            var canRetry = ReconnectPolicy.CanRetry(failed);
            Assert.Equal(expected, canRetry);
        }
    }

    public sealed class CalculateNextBackoff
    {
        [Theory]
        [InlineData(1, 2)]
        [InlineData(8, 16)]
        [InlineData(16, 30)]
        [InlineData(30, 30)]
        public void EachFailure_DoublesTheBackoffUpToTheMaximum(int currentSeconds, int expectedSeconds)
        {
            var current = TimeSpan.FromSeconds(currentSeconds);
            var expected = TimeSpan.FromSeconds(expectedSeconds);

            var next = ReconnectPolicy.CalculateNextBackoff(current);
            Assert.Equal(expected, next);
        }
    }
}
