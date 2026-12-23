using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Events;

namespace PerformanceTester.Orchestration.Tests.Events;

public sealed class PublishWhileTrackingTests
{
    private static readonly Result<string, string> Consumed = new Result<string, string>.Success("consumed");
    private static readonly Result<string, string> TimedOut = new Result<string, string>.Failure("timed out");
    private static readonly Result<int, string> Published = new Result<int, string>.Success(42);
    private static readonly Result<int, string> PublishFailed = new Result<int, string>.Failure("broker gone");

    [Fact]
    public async Task RunAsync_WhenPublishingFails_ShouldStopTheTrackingAndReturnThePublishFailure()
    {
        var trackingStopped = false;
        async Task<Result<string, string>> TrackUntilStopped(CancellationToken token)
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
            Combine,
            CancellationToken.None);

        var failure = Assert.IsType<Result<string, string>.Failure>(run);
        Assert.Equal("broker gone", failure.Error);
        Assert.True(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenPublishingThrows_ShouldStopTheTrackingAndRethrow()
    {
        var trackingStopped = false;
        async Task<Result<string, string>> TrackUntilStopped(CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            trackingStopped = token.IsCancellationRequested;
            return Consumed;
        }

        var run = PublishWhileTracking.RunAsync<int, string, string>(
            TrackUntilStopped,
            () => throw new InvalidOperationException("bug"),
            Combine,
            CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => run);
        Assert.True(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenBothSucceed_ShouldWaitForTheTrackingAndCombineWhatBothReturned()
    {
        var trackingStopped = true;
        async Task<Result<string, string>> TrackAWhile(CancellationToken token)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), CancellationToken.None);
            trackingStopped = token.IsCancellationRequested;
            return Consumed;
        }

        var run = await PublishWhileTracking.RunAsync(
            TrackAWhile,
            () => Task.FromResult(Published),
            Combine,
            CancellationToken.None);

        var success = Assert.IsType<Result<string, string>.Success>(run);
        Assert.Equal("42 consumed", success.Value);
        Assert.False(trackingStopped);
    }

    [Fact]
    public async Task RunAsync_WhenPublishingSucceedsAndTrackingFails_ShouldReturnTheTrackingFailure()
    {
        var run = await PublishWhileTracking.RunAsync(
            _ => Task.FromResult(TimedOut),
            () => Task.FromResult(Published),
            Combine,
            CancellationToken.None);

        var failure = Assert.IsType<Result<string, string>.Failure>(run);
        Assert.Equal("timed out", failure.Error);
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_ShouldThrow()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        async Task<Result<string, string>> Track(CancellationToken token)
        {
            await Task.Delay(Timeout.Infinite, token);
            return Consumed;
        }

        async Task<Result<int, string>> Publish()
        {
            await Task.Delay(Timeout.Infinite, cancelled.Token);
            return Published;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PublishWhileTracking.RunAsync(Track, Publish, Combine, cancelled.Token));
    }

    private static string Combine(int published, string tracked) => $"{published} {tracked}";
}
