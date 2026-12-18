using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class ResultAsyncExtensionsTests
{
    [Fact]
    public void Ensure_WhenSuccessAndPredicateHolds_ReturnsSuccess()
    {
        var result = new Result<int, string>.Success(5);

        var ensured = result.Ensure(x => x > 0, _ => "must be positive");

        Assert.True(ensured.IsSuccess);
        Assert.Equal(5, ensured.SuccessValue);
    }

    [Fact]
    public void Ensure_WhenSuccessAndPredicateFails_ReturnsFailureWithError()
    {
        var result = new Result<int, string>.Success(-5);

        var ensured = result.Ensure(x => x > 0, x => $"{x} is not positive");

        Assert.True(ensured.IsFailure);
        Assert.Equal("-5 is not positive", ensured.FailureError);
    }

    [Fact]
    public void Ensure_WhenFailure_PassesThroughAndDoesNotCallPredicate()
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

    [Fact]
    public async Task BindAsync_WhenSuccess_InvokesBind()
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
    public async Task BindAsync_WhenFailure_ShortCircuits()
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

    [Fact]
    public async Task Tap_WhenSuccess_RunsActionAndPassesValueThrough()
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
    public async Task Tap_WhenFailure_DoesNotRunAction()
    {
        var actionRan = false;
        Result<int, string> failure = new Result<int, string>.Failure("e");
        var task = Task.FromResult(failure);

        var result = await task.Tap(_ => actionRan = true);

        Assert.False(actionRan);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task TapError_WhenFailure_RunsActionWithError()
    {
        string? captured = null;
        Result<int, string> failure = new Result<int, string>.Failure("oops");
        var task = Task.FromResult(failure);

        var result = await task.TapError(e => captured = e);

        Assert.Equal("oops", captured);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task TapError_WhenSuccess_DoesNotRunAction()
    {
        var actionRan = false;
        Result<int, string> success = new Result<int, string>.Success(1);
        var task = Task.FromResult(success);

        var result = await task.TapError(_ => actionRan = true);

        Assert.False(actionRan);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task MapError_WhenFailure_TransformsError()
    {
        Result<int, string> failure = new Result<int, string>.Failure("low");
        var task = Task.FromResult(failure);

        var result = await task.MapError(e => $"mapped:{e}");

        Assert.True(result.IsFailure);
        Assert.Equal("mapped:low", result.FailureError);
    }

    [Fact]
    public async Task MapError_WhenSuccess_PassesThroughUnchanged()
    {
        Result<int, string> success = new Result<int, string>.Success(42);
        var task = Task.FromResult(success);

        var result = await task.MapError(e => $"mapped:{e}");

        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.SuccessValue);
    }

    [Fact]
    public void MapError_OfAResult_WhenFailure_TransformsError()
    {
        Result<int, string> result = new Result<int, string>.Failure("low");

        var mapped = result.MapError(e => $"mapped:{e}");

        Assert.Equal("mapped:low", mapped.FailureError);
    }

    [Fact]
    public void MapError_OfAResult_WhenSuccess_PassesThroughUnchanged()
    {
        Result<int, string> result = new Result<int, string>.Success(42);

        var mapped = result.MapError(e => $"mapped:{e}");

        Assert.Equal(42, mapped.SuccessValue);
    }
}
