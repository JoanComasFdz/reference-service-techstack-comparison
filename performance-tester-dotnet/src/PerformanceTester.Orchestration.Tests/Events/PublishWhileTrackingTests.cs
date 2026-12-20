using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Events;

namespace PerformanceTester.Orchestration.Tests.Events;

public sealed class PublishWhileTrackingTests
{
    private static readonly Result<Unit, string> Consumed = new Result<Unit, string>.Success(Unit.Value);
    private static readonly Result<Unit, string> TimedOut = new Result<Unit, string>.Failure("timed out");
    private static readonly Result<int, string> Published = new Result<int, string>.Success(42);
    private static readonly Result<int, string> PublishFailed = new Result<int, string>.Failure("broker gone");

    [Fact]
    public async Task RunAsync_WhenPublishingFails_ShouldStopTheTrackingAndReturnThePublishFailure()
    {
        var trackingStopped = false;
        async Task<Result<Unit, string>> TrackUntilStopped(CancellationToken token)
        {
            // Only a stop ends this tracking: without one, the test hangs.
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            trackingStopped = token.IsCancellationRequested;
            token.ThrowIfCancellationRequested();
            return Consumed;
        }

        var run = await PublishWhileTracking.RunAsync(
            TrackUntilStopped,
            () => Task.FromResult(PublishFailed),
            CancellationToken.None);

        var failure = Assert.IsType<Result<int, string>.Failure>(run);
        Assert.Equal("broker gone", failure.Error);
        Assert.True(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenPublishingThrows_ShouldStopTheTrackingAndRethrow()
    {
        var trackingStopped = false;
        async Task<Result<Unit, string>> TrackUntilStopped(CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            trackingStopped = token.IsCancellationRequested;
            return Consumed;
        }

        var run = PublishWhileTracking.RunAsync<int>(
            TrackUntilStopped,
            () => throw new InvalidOperationException("bug"),
            CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => run);
        Assert.True(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenBothSucceed_ShouldWaitForTheTrackingAndReturnWhatWasPublished()
    {
        var trackingStopped = true;
        async Task<Result<Unit, string>> TrackAWhile(CancellationToken token)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), CancellationToken.None);
            trackingStopped = token.IsCancellationRequested;
            return Consumed;
        }

        var run = await PublishWhileTracking.RunAsync(
            TrackAWhile,
            () => Task.FromResult(Published),
            CancellationToken.None);

        var success = Assert.IsType<Result<int, string>.Success>(run);
        Assert.Equal(42, success.Value);
        Assert.False(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenPublishingSucceedsAndTrackingFails_ShouldReturnTheTrackingFailure()
    {
        var run = await PublishWhileTracking.RunAsync(
            _ => Task.FromResult(TimedOut),
            () => Task.FromResult(Published),
            CancellationToken.None);

        var failure = Assert.IsType<Result<int, string>.Failure>(run);
        Assert.Equal("timed out", failure.Error);
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_ShouldThrow()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        async Task<Result<Unit, string>> Track(CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token);
            return Consumed;
        }

        async Task<Result<int, string>> Publish()
        {
            await Task.Delay(Timeout.Infinite, cancelled.Token);
            return Published;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PublishWhileTracking.RunAsync(Track, Publish, cancelled.Token));
    }
}
