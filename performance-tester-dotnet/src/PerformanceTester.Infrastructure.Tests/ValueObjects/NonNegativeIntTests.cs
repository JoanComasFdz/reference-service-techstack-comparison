using System.Reflection;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure.Tests.ValueObjects;

public sealed class NonNegativeIntTests
{
    private static readonly string[] ArithmeticOperators =
        ["op_Addition", "op_Subtraction", "op_Multiply", "op_Division", "op_Modulus", "op_Increment", "op_Decrement"];

    [Fact]
    public void NonNegativeInt_ShouldHaveNoArithmetic()
    {
        // Arithmetic that clamped at zero hid bugs (5 - 7 was 0) and lost the derived type: a derived value object
        // offers the operation that can't fail (SampleCount.Next()), and anything else is done on Value.
        var declared = typeof(NonNegativeInt)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Select(method => method.Name)
            .Intersect(ArithmeticOperators);
        Assert.Empty(declared);
    }
}
