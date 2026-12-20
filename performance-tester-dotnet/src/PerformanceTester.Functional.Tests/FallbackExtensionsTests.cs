using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class FallbackExtensionsTests
{
    [Fact]
    public void OptionValueOr_WhenThereIsAValue_ShouldReturnIt()
    {
        var option = new Option<int>.Some(42);

        var value = option.ValueOr(0);

        Assert.Equal(42, value);
    }

    [Fact]
    public void OptionValueOr_WhenThereIsNoValue_ShouldReturnTheFallback()
    {
        var option = new Option<int>.None();

        var value = option.ValueOr(7);

        Assert.Equal(7, value);
    }

    [Fact]
    public void ResultValueOr_WhenItSucceeded_ShouldReturnTheValueWithoutCallingOnFailure()
    {
        var result = new Result<int, string>.Success(42);
        var called = false;

        var value = result.ValueOr(_ =>
        {
            called = true;
            return 0;
        });

        Assert.Equal(42, value);
        Assert.False(called);
    }

    [Fact]
    public void ResultValueOr_WhenItFailed_ShouldReturnWhatOnFailureMakesOfTheError()
    {
        var result = new Result<int, string>.Failure("four");

        var value = result.ValueOr(error => error.Length);

        Assert.Equal(4, value);
    }

    [Fact]
    public void ResultValueOr_WhenOnFailureThrows_ShouldThrow()
    {
        var result = new Result<int, string>.Failure("bad port");

        var thrown = Assert.Throws<ArgumentException>(() => result.ValueOr(error => throw new ArgumentException(error)));

        Assert.Equal("bad port", thrown.Message);
    }
}
