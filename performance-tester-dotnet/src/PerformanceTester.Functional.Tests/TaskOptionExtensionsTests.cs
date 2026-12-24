using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class TaskOptionExtensionsTests
{
    public sealed class AwaitCancellationAsNoneAsync
    {
        [Fact]
        public async Task TheTaskSucceeds_ReturnsSome()
        {
            var task = Task.FromResult(42);

            var awaited = await task.AwaitCancellationAsNoneAsync();

            var expected = new Option<int>.Some(42);
            Assert.Equal(expected, awaited);
        }

        [Fact]
        public async Task TheTaskIsCancelled_ReturnsNone()
        {
            var cancelled = new CancellationToken(canceled: true);
            var task = Task.FromCanceled<int>(cancelled);

            var awaited = await task.AwaitCancellationAsNoneAsync();

            var none = new Option<int>.None();
            Assert.Equal(none, awaited);
        }

        [Fact]
        public async Task TheTaskFails_RethrowsItsException()
        {
            var failure = new InvalidOperationException();
            var task = Task.FromException<int>(failure);

            var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => task.AwaitCancellationAsNoneAsync());

            Assert.Same(failure, thrown);
        }
    }
}
