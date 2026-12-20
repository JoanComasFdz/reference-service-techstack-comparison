using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class TaskOptionExtensionsTests
{
    [Fact]
    public async Task AwaitAsOptionAsync_WhenTheTaskSucceeds_ShouldReturnSome()
    {
        var task = Task.FromResult(42);

        var awaited = await task.AwaitAsOptionAsync();

        var expected = new Option<int>.Some(42);
        Assert.Equal(expected, awaited);
    }

    [Fact]
    public async Task AwaitAsOptionAsync_WhenTheTaskIsCancelled_ShouldReturnNone()
    {
        var cancelled = new CancellationToken(canceled: true);
        var task = Task.FromCanceled<int>(cancelled);

        var awaited = await task.AwaitAsOptionAsync();

        var none = new Option<int>.None();
        Assert.Equal(none, awaited);
    }

    [Fact]
    public async Task AwaitAsOptionAsync_WhenTheTaskFails_ShouldReturnNone()
    {
        var failure = new InvalidOperationException();
        var task = Task.FromException<int>(failure);

        var awaited = await task.AwaitAsOptionAsync();

        var none = new Option<int>.None();
        Assert.Equal(none, awaited);
    }
}
