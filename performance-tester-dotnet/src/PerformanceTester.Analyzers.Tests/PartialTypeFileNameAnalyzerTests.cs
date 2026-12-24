using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using PerformanceTester.Analyzers.FileNames;

namespace PerformanceTester.Analyzers.Tests;

/// <summary>
/// PT0002 checks the file name of the partial types StyleCop's SA1649 skips. Each test compiles one file under the
/// name it gives; a reported type is marked <c>{|#0:…|}</c>.
/// </summary>
public class PartialTypeFileNameAnalyzerTests
{
    [Fact]
    public async Task Analyze_UnionInAFileNamedAfterIt_Allows()
    {
        const string code = """
            public partial record ProcessMonitorProgress
            {
                public partial record Started(int Id);
            }
            """;

        await AllowsAsync("ProcessMonitorProgress.cs", code);
    }

    [Fact]
    public async Task Analyze_RenamedUnion_Reports()
    {
        const string code = """
            public partial record {|#0:MonitorProgress|}
            {
                public partial record Started(int Id);
            }
            """;

        await ReportsAsync("ProcessMonitorProgress.cs", code, "MonitorProgress");
    }

    [Fact]
    public async Task Analyze_RegexClassInAnotherFile_Reports()
    {
        const string code = """
            namespace Text;

            public static partial class {|#0:Runs|}
            {
                public static string Clean(string text) => text.Trim();
            }
            """;

        await ReportsAsync("ControlCharacters.cs", code, "Runs");
    }

    [Fact]
    public async Task Analyze_GenericTypeNamedWithoutItsParameters_Allows()
    {
        const string code = """
            public abstract partial record Result<TSuccess, TFailure>;
            """;

        await AllowsAsync("Result.cs", code);
    }

    [Fact]
    public async Task Analyze_NonPartialTypeInAnotherFile_LeavesItToStyleCop()
    {
        const string code = """
            public sealed record Elsewhere(int A);
            """;

        await AllowsAsync("Probe.cs", code);
    }

    [Fact]
    public async Task Analyze_PartialTypeAfterAnotherType_LeavesItToStyleCop()
    {
        // SA1649 checks the first type, and SA1402 reports the second one.
        const string code = """
            public sealed record Probe(int A);

            public partial record Other;
            """;

        await AllowsAsync("Probe.cs", code);
    }

    [Fact]
    public async Task Analyze_NestedCasesNamedDifferently_Allows()
    {
        const string code = """
            namespace Monitoring;

            public partial record Progress
            {
                public partial record Started(int Id);

                public partial record Stopped(int Id);
            }
            """;

        await AllowsAsync("Progress.cs", code);
    }

    private static async Task ReportsAsync(string fileName, string code, string typeName)
    {
        var expected = new DiagnosticResult(PartialTypeFileNameRule.Descriptor)
            .WithLocation(0)
            .WithArguments(typeName, fileName);
        var test = BuildTest(fileName, code);
        test.ExpectedDiagnostics.Add(expected);
        await test.RunAsync();
    }

    private static async Task AllowsAsync(string fileName, string code)
    {
        var test = BuildTest(fileName, code);
        await test.RunAsync();
    }

    private static CSharpAnalyzerTest<PartialTypeFileNameAnalyzer, DefaultVerifier> BuildTest(string fileName, string code)
    {
        var test = new CSharpAnalyzerTest<PartialTypeFileNameAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        var path = $"/0/{fileName}";
        test.TestState.Sources.Add((path, code));
        return test;
    }
}
