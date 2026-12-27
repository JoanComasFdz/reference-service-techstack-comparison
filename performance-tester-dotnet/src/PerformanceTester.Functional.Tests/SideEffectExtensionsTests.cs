namespace PerformanceTester.Functional.Tests;

public sealed class SideEffectExtensionsTests
{
    public sealed class Tap
    {
        [Fact]
        public void Success_RunsActionAndPassesTheResultThrough()
        {
            var captured = 0;
            Result<int, string> success = new Result<int, string>.Success(7);

            var result = success.Tap(x => captured = x);
            Assert.Equal(7, captured);
            Assert.Same(success, result);
        }

        [Fact]
        public void Failure_DoesNotRunAction()
        {
            var actionRan = false;
            Result<int, string> failure = new Result<int, string>.Failure("e");

            var result = failure.Tap(_ => actionRan = true);
            Assert.False(actionRan);
            Assert.Same(failure, result);
        }

        [Fact]
        public void Some_RunsActionAndPassesTheOptionThrough()
        {
            var captured = string.Empty;
            Option<string> some = new Option<string>.Some("go");

            var option = some.Tap(value => captured = value);
            Assert.Equal("go", captured);
            Assert.Same(some, option);
        }

        [Fact]
        public void None_DoesNotRunAction()
        {
            var actionRan = false;
            Option<string> none = new Option<string>.None();

            var option = none.Tap(_ => actionRan = true);
            Assert.False(actionRan);
            Assert.Same(none, option);
        }
    }

    public sealed class TapFailure
    {
        [Fact]
        public void Failure_RunsActionAndPassesTheResultThrough()
        {
            var captured = string.Empty;
            Result<int, string> failure = new Result<int, string>.Failure("e");

            var result = failure.TapFailure(error => captured = error);
            Assert.Equal("e", captured);
            Assert.Same(failure, result);
        }

        [Fact]
        public void Success_DoesNotRunAction()
        {
            var actionRan = false;
            Result<int, string> success = new Result<int, string>.Success(7);

            var result = success.TapFailure(_ => actionRan = true);
            Assert.False(actionRan);
            Assert.Same(success, result);
        }
    }
}
