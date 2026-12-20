namespace PerformanceTester.Functional.Tests;

public sealed class SideEffectExtensionsTests
{
    [Fact]
    public void Tap_WhenSuccess_RunsActionAndPassesTheResultThrough()
    {
        var captured = 0;
        Result<int, string> success = new Result<int, string>.Success(7);

        var result = success.Tap(x => captured = x);
        Assert.Equal(7, captured);
        Assert.Same(success, result);
    }

    [Fact]
    public void Tap_WhenFailure_DoesNotRunAction()
    {
        var actionRan = false;
        Result<int, string> failure = new Result<int, string>.Failure("e");

        var result = failure.Tap(_ => actionRan = true);
        Assert.False(actionRan);
        Assert.Same(failure, result);
    }

    [Fact]
    public void Tap_WhenSome_RunsActionAndPassesTheOptionThrough()
    {
        var captured = string.Empty;
        Option<string> some = new Option<string>.Some("go");

        var option = some.Tap(value => captured = value);
        Assert.Equal("go", captured);
        Assert.Same(some, option);
    }

    [Fact]
    public void Tap_WhenNone_DoesNotRunAction()
    {
        var actionRan = false;
        Option<string> none = new Option<string>.None();

        var option = none.Tap(_ => actionRan = true);
        Assert.False(actionRan);
        Assert.Same(none, option);
    }
}
