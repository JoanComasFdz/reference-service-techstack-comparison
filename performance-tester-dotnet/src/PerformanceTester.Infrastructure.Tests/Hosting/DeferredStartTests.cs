using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Hosting;

namespace PerformanceTester.Infrastructure.Tests.Hosting;

public sealed class DeferredStartTests
{
    [Fact]
    public async Task Request_BeforeTheHostStops_ShouldHandTheRequestToTheService()
    {
        var start = new DeferredStart<string>();
        using var stopping = new CancellationTokenSource();
        var waiting = start.WaitAsync(stopping.Token);

        var outcome = start.Request("pid 42", () => { });
        var request = await waiting;

        Assert.Equal(DeferredStartOutcome.Accepted, outcome);
        var expected = new Option<string>.Some("pid 42");
        Assert.Equal(expected, request);
    }

    [Fact]
    public void Request_WhenCalledTwice_ShouldAcceptOnlyTheFirst()
    {
        var start = new DeferredStart<string>();
        var accepted = 0;

        var first = start.Request("first", () => accepted++);
        var second = start.Request("second", () => accepted++);

        Assert.Equal(DeferredStartOutcome.Accepted, first);
        Assert.Equal(DeferredStartOutcome.AlreadyRequested, second);
        Assert.Equal(1, accepted);
        var expected = new Option<string>.Some("first");
        Assert.Equal(expected, start.Current);
    }

    [Fact]
    public async Task Request_FromConcurrentCallers_ShouldAcceptExactlyOne()
    {
        var start = new DeferredStart<int>();
        var accepted = 0;
        using var go = new ManualResetEventSlim();
        var callers = Enumerable.Range(0, 16)
            .Select(caller => Task.Run(() =>
            {
                go.Wait();
                return start.Request(caller, () => Interlocked.Increment(ref accepted));
            }))
            .ToArray();

        go.Set();
        var outcomes = await Task.WhenAll(callers);

        Assert.Single(outcomes, outcome => outcome == DeferredStartOutcome.Accepted);
        var refused = outcomes.Count(outcome => outcome == DeferredStartOutcome.AlreadyRequested);
        Assert.Equal(15, refused);
        Assert.Equal(1, accepted);
    }

    [Fact]
    public async Task Request_AfterTheHostStopped_ShouldBeRefused()
    {
        var start = new DeferredStart<string>();
        using var stopping = new CancellationTokenSource();
        var waiting = start.WaitAsync(stopping.Token);
        await stopping.CancelAsync();
        var request = await waiting;

        var accepted = false;
        var outcome = start.Request("too late", () => accepted = true);

        var none = new Option<string>.None();
        Assert.Equal(none, request);
        Assert.Equal(DeferredStartOutcome.HostStopped, outcome);
        Assert.False(accepted);
        Assert.Equal(none, start.Current);
    }

    [Fact]
    public async Task WaitAsync_WhenTheRequestCameFirst_ShouldReturnItEvenIfTheHostIsStopping()
    {
        var start = new DeferredStart<string>();
        using var stopping = new CancellationTokenSource();
        start.Request("just in time", () => { });
        await stopping.CancelAsync();

        var request = await start.WaitAsync(stopping.Token);

        var expected = new Option<string>.Some("just in time");
        Assert.Equal(expected, request);
    }

    [Fact]
    public async Task Request_WhenOnAcceptedThrows_ShouldStillReleaseTheService()
    {
        var start = new DeferredStart<string>();
        using var stopping = new CancellationTokenSource();
        var waiting = start.WaitAsync(stopping.Token);

        Assert.Throws<InvalidOperationException>(() => start.Request("broken reporter", () => throw new InvalidOperationException()));
        var request = await waiting;

        var expected = new Option<string>.Some("broken reporter");
        Assert.Equal(expected, request);
    }
}
