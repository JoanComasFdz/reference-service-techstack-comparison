using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using PerformanceTester.Analyzers.Wrapping;

namespace PerformanceTester.Analyzers.Tests;

/// <summary>
/// PT0003 checks that parameter and argument lists wrap all or nothing, and that an expression body starts on the line
/// of '=>' unless it only forwards. A reported list or body is marked <c>{|#0:…|}</c>.
/// </summary>
public class WrappingAnalyzerTests
{
    [Fact]
    public async Task Analyze_ParametersOnOneLine_Allows()
    {
        const string code = """
            public static class Probe
            {
                public static int Add(int a, int b)
                {
                    return a + b;
                }
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ParametersOnePerLine_Allows()
    {
        const string code = """
            public static class Probe
            {
                public static int Add(
                    int a,
                    int b)
                {
                    return a + b;
                }
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_SeveralParametersOnAContinuationLine_Reports()
    {
        const string code = """
            public static class Probe
            {
                public static int Add{|#0:(
                    int a, int b)|}
                {
                    return a + b;
                }
            }
            """;

        await ReportsAsync(code, WrappingRule.ParametersMessage);
    }

    [Fact]
    public async Task Analyze_ArgumentsSplitUnevenly_Reports()
    {
        const string code = """
            public static class Probe
            {
                public static int Add(int a, int b, int c)
                {
                    return a + b + c;
                }

                public static int Sum()
                {
                    return Add{|#0:(1,
                        2, 3)|};
                }
            }
            """;

        await ReportsAsync(code, WrappingRule.ParametersMessage);
    }

    [Fact]
    public async Task Analyze_MultiLineLambdaAsTheLastArgument_Allows()
    {
        const string code = """
            using System;

            public static class Probe
            {
                public static int Run(int times, Func<int, int> step)
                {
                    return step(times);
                }

                public static int Twice()
                {
                    return Run(2, value =>
                    {
                        return value * 2;
                    });
                }
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ExpressionBodyOnTheArrowLine_Allows()
    {
        const string code = """
            public static class Probe
            {
                public static bool IsPositive(int value) => value > 0;
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ExpressionBodyOnTheNextLine_Reports()
    {
        const string code = """
            public static class Probe
            {
                public static bool IsPositive(int value) =>
                    {|#0:value > 0|};
            }
            """;

        await ReportsAsync(code, WrappingRule.ExpressionBodyMessage);
    }

    [Fact]
    public async Task Analyze_PropertyBodyOnTheNextLine_Reports()
    {
        const string code = """
            public sealed class Probe(int value)
            {
                public bool IsPositive =>
                    {|#0:value > 0|};
            }
            """;

        await ReportsAsync(code, WrappingRule.ExpressionBodyMessage);
    }

    [Fact]
    public async Task Analyze_LambdaBodyOnTheNextLine_Reports()
    {
        const string code = """
            using System;

            public static class Probe
            {
                public static Func<int, bool> IsPositive()
                {
                    return value =>
                        {|#0:value > 0|};
                }
            }
            """;

        await ReportsAsync(code, WrappingRule.ExpressionBodyMessage);
    }

    [Fact]
    public async Task Analyze_ForwardingCallOnTheNextLine_Allows()
    {
        const string code = """
            public static class Probe
            {
                public static int Add(int a, int b)
                {
                    return a + b;
                }

                public static int Increment(int value) =>
                    Add(value, 1);
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ForwardingConstructionOnTheNextLine_Allows()
    {
        const string code = """
            public sealed record Point(int X, int Y);

            public static class Probe
            {
                public static Point Origin() =>
                    new Point(0, 0);
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_CollectionOnTheNextLine_Allows()
    {
        const string code = """
            using System.Collections.Generic;

            public static class Probe
            {
                public static IReadOnlyList<int> Primes =>
                [
                    2,
                    3,
                ];
            }
            """;

        await AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_QueryOnTheNextLine_Allows()
    {
        const string code = """
            using System.Collections.Generic;
            using System.Linq;

            public static class Probe
            {
                public static IEnumerable<int> Doubled(IEnumerable<int> values) =>
                    from value in values
                    select value * 2;
            }
            """;

        await AllowsAsync(code);
    }

    private static async Task ReportsAsync(string code, string message)
    {
        var expected = new DiagnosticResult(WrappingRule.Descriptor)
            .WithLocation(0)
            .WithArguments(message);
        var test = BuildTest(code);
        test.ExpectedDiagnostics.Add(expected);
        await test.RunAsync();
    }

    private static async Task AllowsAsync(string code)
    {
        var test = BuildTest(code);
        await test.RunAsync();
    }

    private static CSharpAnalyzerTest<WrappingAnalyzer, DefaultVerifier> BuildTest(string code)
    {
        var test = new CSharpAnalyzerTest<WrappingAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        test.TestState.Sources.Add(code);
        return test;
    }
}
