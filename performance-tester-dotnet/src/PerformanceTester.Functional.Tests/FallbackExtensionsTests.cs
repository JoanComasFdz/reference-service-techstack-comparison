using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class FallbackExtensionsTests
{
    public sealed class OptionValueOr
    {
        [Fact]
        public void ThereIsAValue_ReturnsIt()
        {
            var option = new Option<int>.Some(42);

            var value = option.ValueOr(0);

            Assert.Equal(42, value);
        }

        [Fact]
        public void ThereIsNoValue_ReturnsTheFallback()
        {
            var option = new Option<int>.None();

            var value = option.ValueOr(7);

            Assert.Equal(7, value);
        }
    }

    public sealed class ResultValueOr
    {
        [Fact]
        public void ItSucceeded_ReturnsTheValueWithoutCallingOnFailure()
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
        public void ItFailed_ReturnsWhatOnFailureMakesOfTheError()
        {
            var result = new Result<int, string>.Failure("four");

            var value = result.ValueOr(error => error.Length);

            Assert.Equal(4, value);
        }

        [Fact]
        public void OnFailureThrows_Throws()
        {
            var result = new Result<int, string>.Failure("bad port");

            var thrown = Assert.Throws<ArgumentException>(() => result.ValueOr(error => throw new ArgumentException(error)));

            Assert.Equal("bad port", thrown.Message);
        }
    }
}
