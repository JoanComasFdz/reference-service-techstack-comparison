using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using PerformanceTester.Analyzers.Arguments;

namespace PerformanceTester.Analyzers.Tests;

/// <summary>
/// Runs <see cref="ArgumentsAnalyzer"/> over a piece of code, compiled against .NET's reference assemblies
/// together with <see cref="Prelude"/>, the types the examples use; as production code, or as a test project
/// (<c>build_property.IsTestProject = true</c>, as src/Directory.Build.props makes visible).
/// Mark the reported argument with <c>{|#0:…|}</c>; any other diagnostic, or none, fails the test.
/// </summary>
internal static class ArgumentsVerifier
{
    private const string Prelude = """
        using System;
        using System.Collections.Generic;
        using System.ComponentModel;
        using System.Linq;
        using System.Threading.Tasks;

        public sealed record ProcessId(int Value);
        public sealed record MonitoringRequested(ProcessId ProcessId);
        public sealed record Sampling(double Cpu, int Count);
        public sealed record KeepSampling(Sampling Next, IReadOnlyList<string> Actions);
        public sealed record StopSampling(IReadOnlyList<object> Actions);
        public sealed record LogReadFailed(ProcessId ProcessId, string Error);
        public sealed record Observation(double Cpu);

        public sealed record CpuPercent(double Value)
        {
            public static CpuPercent Parse(double value) => new(value);
        }

        public sealed record ServiceName(string Value)
        {
            public static ServiceName Parse(string value) => new(value);

            public ServiceName OrThrow() => this;
        }

        public sealed record SystemInfo(string Cpu);
        public sealed record Results(int Count);
        public sealed record Report(DateTime Date, SystemInfo? Info, Results? Results);

        public static class SystemInfoBuilder
        {
            public static SystemInfo CreateDefault() => new("cpu");
        }

        public sealed class ReportBuilder(DateTime date)
        {
            private SystemInfo? _info;
            private Results? _results;

            public ReportBuilder WithSystemInfo(SystemInfo info)
            {
                _info = info;
                return this;
            }

            public ReportBuilder WithResults(Results results)
            {
                _results = results;
                return this;
            }

            public Report Build() => new(date, _info, _results);
        }

        public static class Assert
        {
            public static void Equal(object expected, object actual)
            {
            }

            public static void True(bool condition)
            {
            }

            public static void False(bool condition)
            {
            }
        }

        public static class Calls
        {
            public static void Use(object value)
            {
            }

            public static void Use(object first, object second)
            {
            }

            public static void UseList(IReadOnlyList<int> items)
            {
            }

            public static void UseText(string text)
            {
            }

            public static void Stamp(DateTimeOffset at)
            {
            }

            public static int Next() => 1;

            public static Task<int> NextAsync() => Task.FromResult(1);

            public static Observation Observe() => new(1);

            public static T Match<T>(int value, Func<int, T> positive, Func<int, T> other) => value > 0 ? positive(value) : other(value);
        }

        """;

    private const string TestProjectConfig = """
        is_global = true
        build_property.IsTestProject = true
        """;

    public static async Task ReportsAsync(string code, string shape)
    {
        var expected = new DiagnosticResult(ArgumentsRule.Descriptor)
            .WithLocation(0)
            .WithArguments(shape);
        var test = new CSharpAnalyzerTest<ArgumentsAnalyzer, DefaultVerifier>
        {
            TestCode = Prelude + code,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        test.ExpectedDiagnostics.Add(expected);
        await test.RunAsync();
    }

    public static async Task AllowsAsync(string code)
    {
        var test = new CSharpAnalyzerTest<ArgumentsAnalyzer, DefaultVerifier>
        {
            TestCode = Prelude + code,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        await test.RunAsync();
    }

    public static async Task ReportsInTestsAsync(string code, string shape)
    {
        var expected = new DiagnosticResult(ArgumentsRule.Descriptor)
            .WithLocation(0)
            .WithArguments(shape);
        var test = new CSharpAnalyzerTest<ArgumentsAnalyzer, DefaultVerifier>
        {
            TestCode = Prelude + code,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        test.TestState.AnalyzerConfigFiles.Add(("/.globalconfig", TestProjectConfig));
        test.ExpectedDiagnostics.Add(expected);
        await test.RunAsync();
    }

    public static async Task AllowsInTestsAsync(string code)
    {
        var test = new CSharpAnalyzerTest<ArgumentsAnalyzer, DefaultVerifier>
        {
            TestCode = Prelude + code,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net100,
        };
        test.TestState.AnalyzerConfigFiles.Add(("/.globalconfig", TestProjectConfig));
        await test.RunAsync();
    }
}
