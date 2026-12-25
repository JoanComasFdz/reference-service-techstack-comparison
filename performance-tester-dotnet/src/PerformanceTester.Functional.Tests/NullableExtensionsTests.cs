using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class NullableExtensionsTests
{
    public sealed class ToNullable
    {
        [Fact]
        public void AReferenceValue_ReturnsIt()
        {
            var option = new Option<string>.Some("DDR5");

            var value = option.ToNullable();

            Assert.Equal("DDR5", value);
        }

        [Fact]
        public void NoReferenceValue_ReturnsNull()
        {
            var option = new Option<string>.None();

            var value = option.ToNullable();

            Assert.Null(value);
        }

        [Fact]
        public void ANumber_ReturnsIt()
        {
            var option = new Option<double>.Some(3686.4);

            var value = option.ToNullable();

            Assert.Equal(3686.4, value);
        }

        [Fact]
        public void NoNumber_ReturnsNull()
        {
            var option = new Option<double>.None();

            var value = option.ToNullable();

            Assert.Null(value);
        }
    }
}
