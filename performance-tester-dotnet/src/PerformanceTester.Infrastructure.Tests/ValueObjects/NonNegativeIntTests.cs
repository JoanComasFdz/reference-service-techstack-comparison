using System.Reflection;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ValueObjects;

public sealed class NonNegativeIntTests
{
    private static readonly string[] ArithmeticOperators =
        ["op_Addition", "op_Subtraction", "op_Multiply", "op_Division", "op_Modulus", "op_Increment", "op_Decrement"];

    [Fact]
    public void TheType_HasNoArithmetic()
    {
        // Arithmetic that clamped at zero hid bugs (5 - 7 was 0) and lost the derived type: a derived value object
        // offers the operation that can't fail (SampleCount.Next()), and anything else is done on Value.
        var declared = typeof(NonNegative<int, EventCount>)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => method.Name)
            .Intersect(ArithmeticOperators);
        Assert.Empty(declared);
    }

    public new sealed class ToString
    {
        [Fact]
        public void UnderAnotherCulture_WritesTheInvariantNumber()
        {
            var count = EventCount.Parse(12345).OrThrow();
            var shown = Cultures.Under(Cultures.Finnish, () => count.ToString());
            Assert.Equal("12345", shown);
        }
    }

    public sealed class Parse
    {
        [Fact]
        public void Negative_WritesTheValueInTheInvariantCulture()
        {
            var parsed = Cultures.Under(Cultures.Finnish, () => EventCount.Parse(-5));
            var failure = Assert.IsType<Result<EventCount, string>.Failure>(parsed);
            Assert.Equal("Event count cannot be negative (got: -5)", failure.Error);
        }
    }
}
