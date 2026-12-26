using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class ResultAsyncExtensionsTests
{
    public sealed class Ensure
    {
        [Fact]
        public void SuccessAndPredicateHolds_ReturnsSuccess()
        {
            var result = new Result<int, string>.Success(5);

            var ensured = result.Ensure(x => x > 0, _ => "must be positive");

            Assert.True(ensured.IsSuccess);
            Assert.Equal(5, ensured.SuccessValue);
        }

        [Fact]
        public void SuccessAndPredicateFails_ReturnsFailureWithError()
        {
            var result = new Result<int, string>.Success(-5);

            var ensured = result.Ensure(x => x > 0, x => $"{x} is not positive");

            Assert.True(ensured.IsFailure);
            Assert.Equal("-5 is not positive", ensured.FailureError);
        }

        [Fact]
        public void Failure_PassesThroughAndDoesNotCallPredicate()
        {
            var result = new Result<int, string>.Failure("boom");
            var predicateCalled = false;

            var ensured = result.Ensure(
                x =>
                {
                    predicateCalled = true;
                    return true;
                },
                _ => "err");

            Assert.True(ensured.IsFailure);
            Assert.Equal("boom", ensured.FailureError);
            Assert.False(predicateCalled);
        }
    }

    public sealed class BindAsync
    {
        [Fact]
        public async Task Success_InvokesBind()
        {
            var result = new Result<int, string>.Success(3);

            var bound = await result.BindAsync(x =>
            {
                Result<string, string> next = new Result<string, string>.Success($"v{x}");
                return Task.FromResult(next);
            });

            Assert.True(bound.IsSuccess);
            Assert.Equal("v3", bound.SuccessValue);
        }

        [Fact]
        public async Task Failure_ShortCircuits()
        {
            var result = new Result<int, string>.Failure("bad");
            var bindCalled = false;

            var bound = await result.BindAsync(x =>
            {
                bindCalled = true;
                Result<string, string> next = new Result<string, string>.Success("ignored");
                return Task.FromResult(next);
            });

            Assert.True(bound.IsFailure);
            Assert.Equal("bad", bound.FailureError);
            Assert.False(bindCalled);
        }
    }

    public sealed class Tap
    {
        [Fact]
        public async Task Success_RunsActionAndPassesValueThrough()
        {
            var captured = 0;
            Result<int, string> success = new Result<int, string>.Success(7);
            var task = Task.FromResult(success);

            var result = await task.Tap(x => captured = x);

            Assert.Equal(7, captured);
            Assert.True(result.IsSuccess);
            Assert.Equal(7, result.SuccessValue);
        }

        [Fact]
        public async Task Failure_DoesNotRunAction()
        {
            var actionRan = false;
            Result<int, string> failure = new Result<int, string>.Failure("e");
            var task = Task.FromResult(failure);

            var result = await task.Tap(_ => actionRan = true);

            Assert.False(actionRan);
            Assert.True(result.IsFailure);
        }
    }

    public sealed class TapFailureAsync
    {
        [Fact]
        public async Task Failure_RunsActionWithTheErrorAndPassesItThrough()
        {
            var captured = "";
            Result<int, string> failure = new Result<int, string>.Failure("e");

            var result = await failure.TapFailureAsync(error =>
            {
                captured = error;
                return Task.CompletedTask;
            });

            Assert.Equal("e", captured);
            Assert.True(result.IsFailure);
        }

        [Fact]
        public async Task Success_DoesNotRunAction()
        {
            var actionRan = false;
            Result<int, string> success = new Result<int, string>.Success(7);

            var result = await success.TapFailureAsync(_ =>
            {
                actionRan = true;
                return Task.CompletedTask;
            });

            Assert.False(actionRan);
            Assert.Equal(7, result.SuccessValue);
        }
    }

    public sealed class MapError
    {
        [Fact]
        public async Task Failure_TransformsError()
        {
            Result<int, string> failure = new Result<int, string>.Failure("low");
            var task = Task.FromResult(failure);

            var result = await task.MapError(e => $"mapped:{e}");

            Assert.True(result.IsFailure);
            Assert.Equal("mapped:low", result.FailureError);
        }

        [Fact]
        public async Task Success_PassesThroughUnchanged()
        {
            Result<int, string> success = new Result<int, string>.Success(42);
            var task = Task.FromResult(success);

            var result = await task.MapError(e => $"mapped:{e}");

            Assert.True(result.IsSuccess);
            Assert.Equal(42, result.SuccessValue);
        }

        [Fact]
        public void ResultFailure_TransformsError()
        {
            Result<int, string> result = new Result<int, string>.Failure("low");

            var mapped = result.MapError(e => $"mapped:{e}");

            Assert.Equal("mapped:low", mapped.FailureError);
        }

        [Fact]
        public void ResultSuccess_PassesThroughUnchanged()
        {
            Result<int, string> result = new Result<int, string>.Success(42);

            var mapped = result.MapError(e => $"mapped:{e}");

            Assert.Equal(42, mapped.SuccessValue);
        }
    }
}
