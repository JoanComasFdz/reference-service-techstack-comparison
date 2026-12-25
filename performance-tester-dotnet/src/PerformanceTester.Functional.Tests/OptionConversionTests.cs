using PerformanceTester.Functional;

namespace PerformanceTester.Functional.Tests;

public sealed class OptionConversionTests
{
    public sealed class ToOption
    {
        [Fact]
        public void AValue_IsSome()
        {
            double? value = 3.5;

            var option = value.ToOption();

            var some = Assert.IsType<Option<double>.Some>(option);
            Assert.Equal(3.5, some.Value);
        }

        [Fact]
        public void Null_IsNone()
        {
            double? value = null;

            var option = value.ToOption();

            Assert.IsType<Option<double>.None>(option);
        }
    }

    public sealed class Choose
    {
        [Fact]
        public void SomeValuesMissing_KeepsTheOthersInOrder()
        {
            int[] numbers = [1, 2, 3, 4];
            int[] expected = [20, 40];

            var even = numbers.Choose(TenfoldIfEven);

            Assert.Equal(expected, even);
        }

        private static Option<int> TenfoldIfEven(int number)
        {
            return number % 2 == 0 ? new Option<int>.Some(number * 10) : new Option<int>.None();
        }
    }
}
