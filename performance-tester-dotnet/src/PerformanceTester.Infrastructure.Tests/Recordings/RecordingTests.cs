using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;

namespace PerformanceTester.Infrastructure.Tests.Recordings;

public sealed class RecordingTests
{
    private const string What = "Test monitoring";
    private static readonly Result<Unit, string> Sampled = new Result<Unit, string>.Success(Unit.Value);
    private static readonly IReadOnlyList<int> Samples = [1, 2, 3];

    [Fact]
    public async Task StartAsync_WhenTheLoopHasItsFirstSample_ShouldReturnARecordingThatStopsWithTheSamples()
    {
        var stopped = false;

        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => SampleUntilStoppedAsync(signal, stop, () => stopped = true), CancellationToken.None);
        var recording = started.OrThrow();
        Assert.False(stopped);
        var samples = await recording.StopAsync();
        Assert.Same(Samples, samples);
        Assert.True(stopped);
    }

    [Fact]
    public async Task StartAsync_WhenTheLoopCantSample_ShouldFailWithItsReasonAndStopTheLoop()
    {
        var stopped = false;

        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => FailThenWaitAsync(signal, stop, () => stopped = true), CancellationToken.None);
        var failure = Assert.IsType<Result<Recording<IReadOnlyList<int>>, string>.Failure>(started);
        Assert.Equal("unreadable", failure.Error);
        Assert.True(stopped);
    }

    [Fact]
    public async Task StartAsync_WhenTheLoopEndsWithoutASample_ShouldFailNamingWhatIsRecorded()
    {
        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => EndAtOnceAsync(), CancellationToken.None);
        var failure = Assert.IsType<Result<Recording<IReadOnlyList<int>>, string>.Failure>(started);
        Assert.Equal("Test monitoring stopped before collecting a sample", failure.Error);
    }

    [Fact]
    public async Task StartAsync_WhenTheLoopThrowsBeforeASample_ShouldThrowItsError()
    {
        var exception = await Record.ExceptionAsync(() => Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => ThrowAsync(), CancellationToken.None));
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public async Task StartAsync_WhenCancelledBeforeTheFirstSample_ShouldThrowAndStopTheLoop()
    {
        var stopped = false;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Record.ExceptionAsync(() => Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => WaitWithoutSampleAsync(stop, () => stopped = true), cancellation.Token));
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
        Assert.True(stopped);
    }

    [Fact]
    public async Task StopAsync_WhenCalledTwice_ShouldReturnTheSameSamples()
    {
        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => SampleUntilStoppedAsync(signal, stop, () => { }), CancellationToken.None);
        var recording = started.OrThrow();

        var first = await recording.StopAsync();
        var second = await recording.StopAsync();
        Assert.Same(first, second);
    }

    [Fact]
    public async Task StopAsync_AfterDisposeAsync_ShouldReturnTheSamples()
    {
        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => SampleUntilStoppedAsync(signal, stop, () => { }), CancellationToken.None);
        var recording = started.OrThrow();
        await recording.DisposeAsync();

        var samples = await recording.StopAsync();
        Assert.Same(Samples, samples);
    }

    [Fact]
    public async Task StopAsync_WhenTheLoopThrows_ShouldThrowItsError()
    {
        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => SampleThenThrowWhenStoppedAsync(signal, stop), CancellationToken.None);
        var recording = started.OrThrow();

        var exception = await Record.ExceptionAsync(() => recording.StopAsync());
        Assert.IsType<InvalidOperationException>(exception);
    }

    [Fact]
    public async Task DisposeAsync_WhenTheLoopThrows_ShouldNotThrow()
    {
        var started = await Recording<IReadOnlyList<int>>.StartAsync(What, (signal, stop) => SampleThenThrowWhenStoppedAsync(signal, stop), CancellationToken.None);
        var recording = started.OrThrow();

        var exception = await Record.ExceptionAsync(() => recording.DisposeAsync().AsTask());
        Assert.Null(exception);
    }

    private static async Task<IReadOnlyList<int>> SampleUntilStoppedAsync(
        Action<Result<Unit, string>> signal,
        CancellationToken stop,
        Action onStopped)
    {
        signal(Sampled);
        await WaitUntilStoppedAsync(stop);
        onStopped();
        return Samples;
    }

    private static async Task<IReadOnlyList<int>> FailThenWaitAsync(
        Action<Result<Unit, string>> signal,
        CancellationToken stop,
        Action onStopped)
    {
        var failed = new Result<Unit, string>.Failure("unreadable");
        signal(failed);
        await WaitUntilStoppedAsync(stop);
        onStopped();
        return [];
    }

    private static async Task<IReadOnlyList<int>> WaitWithoutSampleAsync(CancellationToken stop, Action onStopped)
    {
        await WaitUntilStoppedAsync(stop);
        onStopped();
        return [];
    }

    private static async Task<IReadOnlyList<int>> SampleThenThrowWhenStoppedAsync(Action<Result<Unit, string>> signal, CancellationToken stop)
    {
        signal(Sampled);
        await WaitUntilStoppedAsync(stop);
        throw new InvalidOperationException("A bug in the loop");
    }

    private static async Task<IReadOnlyList<int>> EndAtOnceAsync()
    {
        await Task.Yield();
        return [];
    }

    private static async Task<IReadOnlyList<int>> ThrowAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("A bug in the loop");
    }

    private static async Task WaitUntilStoppedAsync(CancellationToken stop)
    {
        var waiting = Task.Delay(Timeout.Infinite, stop);
        await waiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }
}
