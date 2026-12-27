using PerformanceTester.Functional;
using PerformanceTester.Setup.Polling;

namespace PerformanceTester.Setup.Tests.Polling;

public sealed class RetryTests
{
    private static readonly TimeSpan OneMillisecond = TimeSpan.FromMilliseconds(1);

    private static Task<Result<int, string>> Succeed(int value)
    {
        var success = new Result<int, string>.Success(value);
        return Task.FromResult<Result<int, string>>(success);
    }

    private static Task<Result<int, string>> Fail(string error)
    {
        var failure = new Result<int, string>.Failure(error);
        return Task.FromResult<Result<int, string>>(failure);
    }

    public sealed class CountAttemptsWithin
    {
        [Theory]
        [InlineData(5000, 1000, 5)]
        [InlineData(5500, 1000, 6)]
        [InlineData(1000, 1000, 1)]
        [InlineData(0, 1000, 1)]
        [InlineData(30000, 1000, 30)]
        public void TimeoutAndInterval_IsTheCeilingOfTheirRatioAndAtLeastOne(int timeoutMs, int intervalMs, int expected)
        {
            var timeout = TimeSpan.FromMilliseconds(timeoutMs);
            var interval = TimeSpan.FromMilliseconds(intervalMs);
            var attempts = Retry.CountAttemptsWithin(timeout, interval);
            Assert.Equal(expected, attempts);
        }
    }

    public sealed class RunUntilSuccessAsync
    {
        [Fact]
        public async Task FirstAttemptSucceeds_DoesNotTryAgain()
        {
            int[] onlyTheFirst = [1];

            var attempts = new List<int>();
            var result = await Retry.RunUntilSuccessAsync(
                (attempt, _) =>
                {
                    attempts.Add(attempt);
                    return Succeed(10);
                },
                maxAttempts: 5,
                OneMillisecond,
                CancellationToken.None);
            var value = result.OrThrow();
            Assert.Equal(10, value);
            Assert.Equal(onlyTheFirst, attempts);
        }

        [Fact]
        public async Task ThirdAttemptSucceeds_StopsThere()
        {
            int[] threeAttempts = [1, 2, 3];

            var attempts = new List<int>();
            var result = await Retry.RunUntilSuccessAsync(
                (attempt, _) =>
                {
                    attempts.Add(attempt);
                    return attempt >= 3 ? Succeed(attempt) : Fail($"fail {attempt}");
                },
                maxAttempts: 5,
                OneMillisecond,
                CancellationToken.None);
            var value = result.OrThrow();
            Assert.Equal(3, value);
            Assert.Equal(threeAttempts, attempts);
        }

        [Fact]
        public async Task EveryAttemptFails_ReturnsTheLastFailureAfterMaxAttempts()
        {
            int[] fiveAttempts = [1, 2, 3, 4, 5];

            var attempts = new List<int>();
            var result = await Retry.RunUntilSuccessAsync(
                (attempt, _) =>
                {
                    attempts.Add(attempt);
                    return Fail($"fail {attempt}");
                },
                maxAttempts: 5,
                OneMillisecond,
                CancellationToken.None);
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("fail 5", failure.Error);
            Assert.Equal(fiveAttempts, attempts);
        }

        [Fact]
        public async Task FailureThatIsNotRetried_ReturnsItAfterOneAttempt()
        {
            int[] onlyTheFirst = [1];

            var attempts = new List<int>();
            var result = await Retry.RunUntilSuccessAsync(
                (attempt, _) =>
                {
                    attempts.Add(attempt);
                    return Fail("final");
                },
                error => error != "final",
                (number, error) => { },
                maxAttempts: 5,
                OneMillisecond,
                CancellationToken.None);
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("final", failure.Error);
            Assert.Equal(onlyTheFirst, attempts);
        }

        [Fact]
        public async Task FailuresThatAreRetried_ReachOnRetryButTheReturnedOneDoesNot()
        {
            (int Attempt, string Error)[] theRetriedOnes = [(1, "fail 1"), (2, "fail 2")];

            var retried = new List<(int Attempt, string Error)>();
            var result = await Retry.RunUntilSuccessAsync(
                (attempt, _) => Fail($"fail {attempt}"),
                error => true,
                (number, error) => retried.Add((number, error)),
                maxAttempts: 3,
                OneMillisecond,
                CancellationToken.None);
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("fail 3", failure.Error);
            Assert.Equal(theRetriedOnes, retried);
        }

        [Fact]
        public async Task SlowAttempts_StillRunMaxAttempts()
        {
            var attempts = 0;
            var result = await Retry.RunUntilSuccessAsync(
                async (attempt, ct) =>
                {
                    attempts++;
                    // Each attempt is slower than the interval; the count doesn't depend on the clock.
                    await Task.Delay(TimeSpan.FromMilliseconds(20), ct);
                    return await Fail($"fail {attempt}");
                },
                maxAttempts: 5,
                OneMillisecond,
                CancellationToken.None);
            var failure = Assert.IsType<Result<int, string>.Failure>(result);
            Assert.Equal("fail 5", failure.Error);
            Assert.Equal(5, attempts);
        }

        [Fact]
        public async Task LastAttempt_IsNotFollowedByAWait()
        {
            var interval = TimeSpan.FromSeconds(5);
            var started = DateTime.UtcNow;
            await Retry.RunUntilSuccessAsync((_, _) => Fail("nope"), maxAttempts: 1, interval, CancellationToken.None);
            var elapsed = DateTime.UtcNow - started;
            Assert.True(elapsed < interval, $"Expected no wait after the only attempt, but it took {elapsed}");
        }

        [Fact]
        public async Task TokenAlreadyCancelled_ThrowsWithoutAttempting()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var attempts = 0;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Retry.RunUntilSuccessAsync(
                (_, _) =>
                {
                    attempts++;
                    return Fail("x");
                },
                maxAttempts: 5,
                OneMillisecond,
                cts.Token));
            Assert.Equal(0, attempts);
        }

        [Fact]
        public async Task ZeroMaxAttempts_ThrowsWithoutAttempting()
        {
            var attempts = 0;
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Retry.RunUntilSuccessAsync(
                (_, _) =>
                {
                    attempts++;
                    return Fail("x");
                },
                maxAttempts: 0,
                OneMillisecond,
                CancellationToken.None));
            Assert.Equal(0, attempts);
        }
    }
}
