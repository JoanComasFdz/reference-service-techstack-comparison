using System.Reflection;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ValueObjects;

public sealed class NonNegativeDoubleTests
{
    private static readonly string[] ArithmeticOperators =
        ["op_Addition", "op_Subtraction", "op_Multiply", "op_Division", "op_Modulus", "op_Increment", "op_Decrement"];

    [Fact]
    public void NonNegativeDouble_ShouldHaveNoArithmetic()
    {
        // Arithmetic that clamped at zero hid bugs (5 - 7 was 0) and lost the derived type: a derived value object
        // offers the operation that can't fail (SampleCount.Next()), and anything else is done on Value.
        var declared = typeof(NonNegative<double>)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => method.Name)
            .Intersect(ArithmeticOperators);
        Assert.Empty(declared);
    }

    [Fact]
    public void ToString_UnderAnotherCulture_ShouldWriteTheInvariantNumber()
    {
        var rate = EventsPerSecond.Parse(443.8191).OrThrow();
        var shown = Cultures.Under(Cultures.Finnish, () => rate.ToString());
        Assert.Equal("443.8191", shown);
    }

    [Fact]
    public void Parse_WhenNegative_ShouldWriteTheValueInTheInvariantCulture()
    {
        var parsed = Cultures.Under(Cultures.Finnish, () => EventsPerSecond.Parse(-1.5));
        var failure = Assert.IsType<Result<EventsPerSecond, string>.Failure>(parsed);
        Assert.Equal("Events per second cannot be negative (got: -1.5)", failure.Error);
    }
}
