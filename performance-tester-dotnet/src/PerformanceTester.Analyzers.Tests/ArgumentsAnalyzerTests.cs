namespace PerformanceTester.Analyzers.Tests;

/// <summary>
/// One test per shape the Arguments rule flags or allows, mostly with the rule's own examples
/// (docs/coding-guidelines/project-rules.md#arguments).
/// </summary>
public class ArgumentsAnalyzerTests
{
    private const string ObjectCreation = "an object creation";
    private const string CallResult = "a call's result";
    private const string Collection = "a collection built inline";

    [Fact]
    public async Task Analyze_ConstructionAsArgument_Reports()
    {
        const string code = """
            public static class Monitor
            {
                public static void Start(Action<MonitoringRequested> reportProgress, ProcessId processId)
                {
                    reportProgress({|#0:new MonitoringRequested(processId)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_TargetTypedConstructionAsArgument_Reports()
    {
        const string code = """
            public static class Monitor
            {
                public static void Start(Action<MonitoringRequested> reportProgress, ProcessId processId)
                {
                    reportProgress({|#0:new(processId)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_AnonymousObjectAsArgument_Reports()
    {
        const string code = """
            public static class Logging
            {
                public static void Log(int count)
                {
                    Calls.Use({|#0:new { Count = count }|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_ConstructionNestedInConstruction_Reports()
    {
        const string code = """
            public static class Sampler
            {
                public static KeepSampling Keep(double cpu, int count, IReadOnlyList<string> actions) =>
                    new KeepSampling({|#0:new Sampling(cpu, count)|}, actions);
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_CallResultAsArgument_Reports()
    {
        const string code = """
            public static class Readings
            {
                public static CpuPercent Round(double cpu) => CpuPercent.Parse({|#0:Math.Round(cpu, 2)|});
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_AwaitedCallAsArgument_Reports()
    {
        const string code = """
            public static class Readings
            {
                public static async Task ReadAsync()
                {
                    Calls.Use({|#0:await Calls.NextAsync()|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_MemberOfCallResultAsArgument_Reports()
    {
        const string code = """
            public static class Readings
            {
                public static void Read()
                {
                    Calls.Use({|#0:Calls.Observe().Cpu|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_ConditionalCallAsArgument_Reports()
    {
        const string code = """
            public static class Readings
            {
                public static void Read(string? text)
                {
                    Calls.Use({|#0:text?.Trim()!|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_ChainAsArgument_Reports()
    {
        const string code = """
            public static class Readings
            {
                public static void Read(IEnumerable<int> items)
                {
                    Calls.Use({|#0:items.Where(item => item > 0).Select(item => item * 2)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_CollectionExpressionAsArgument_Reports()
    {
        const string code = """
            public static class Sampler
            {
                public static StopSampling Stop(ProcessId pid, string error) =>
                    new StopSampling({|#0:[new LogReadFailed(pid, error)]|});
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Collection);
    }

    [Fact]
    public async Task Analyze_ArrayCreationAsArgument_Reports()
    {
        const string code = """
            public static class Buffers
            {
                public static void Fill()
                {
                    Calls.Use({|#0:new byte[4096]|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Collection);
    }

    [Fact]
    public async Task Analyze_ImplicitArrayAsArgument_Reports()
    {
        const string code = """
            public static class Buffers
            {
                public static void Fill(int first, int second)
                {
                    Calls.Use({|#0:new[] { first, second }|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Collection);
    }

    [Fact]
    public async Task Analyze_CallInBaseInitializer_Reports()
    {
        const string code = """
            public class Base(int value)
            {
                public int Value { get; } = value;
            }

            public sealed class Derived : Base
            {
                public Derived()
                    : base({|#0:Calls.Next()|})
                {
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_CallInThisInitializer_Reports()
    {
        const string code = """
            public sealed class Counter
            {
                public Counter()
                    : this({|#0:Calls.Next()|})
                {
                }

                public Counter(int start)
                {
                    Start = start;
                }

                public int Start { get; }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_ConstructionInPrimaryConstructorBase_Reports()
    {
        const string code = """
            public abstract record Step(Sampling Sampling);

            public sealed record FirstStep(double Cpu) : Step({|#0:new Sampling(Cpu, 0)|});
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_ConstructionInLambdaBody_Reports()
    {
        const string code = """
            public static class Sampler
            {
                public static void Report(IEnumerable<double> readings) =>
                    readings.ToList().ForEach(cpu => Calls.Use({|#0:new Sampling(cpu, 1)|}));
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_ShortLambdaCallingSimpleMember_Reports()
    {
        // The rule allows this ("a short lambda may call a simple member"); the analyzer has no definition of
        // "simple member" yet, so it reports it. Asked in the analyzer's PR.
        const string code = """
            public static class Naming
            {
                public static IEnumerable<ServiceName> Clean(IEnumerable<string> candidates) =>
                    candidates.Select(candidate => new ServiceName({|#0:candidate.Trim()|}));
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Theory]
    [InlineData("value")]
    [InlineData("holder.Cpu")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("null!")]
    [InlineData("new int[] { }")]
    [InlineData("value + 1")]
    [InlineData("value > 0 ? value : -value")]
    [InlineData("(object)value")]
    [InlineData("holder with { Cpu = 2 }")]
    [InlineData("nameof(value)")]
    [InlineData("typeof(int)")]
    [InlineData("default(int)")]
    [InlineData("$\"{value} items\"")]
    public async Task Analyze_SimpleExpressionAsArgument_Allows(string argument)
    {
        var code = $$"""
            public static class Simple
            {
                public static void Run(int value, Observation holder)
                {
                    Calls.Use({{argument}});
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_EmptyCollectionAsArgument_Allows()
    {
        const string code = """
            public static class Simple
            {
                public static void Run()
                {
                    Calls.UseList([]);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_OperatorOverCall_Allows()
    {
        // An operator is a simple expression, whatever its operands are. Whether a call under an operator or in an
        // interpolation should be reported is asked in the analyzer's PR.
        const string code = """
            public static class Simple
            {
                public static void Run(int value, string path)
                {
                    Calls.Use(value + Calls.Next(), $"{System.IO.Path.GetFileName(path)}");
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_LambdaAsArgument_Allows()
    {
        const string code = """
            public static class Observations
            {
                public static string Describe(int value) =>
                    Calls.Match(value, positive => "running", other => "exited");
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ReturnedConstruction_Allows()
    {
        const string code = """
            public static class Observations
            {
                public static Observation Read(double cpu)
                {
                    return new Observation(cpu);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ConstructionAsMatchArm_Allows()
    {
        const string code = """
            public static class Sampler
            {
                public static Sampling Decide(int value, double cpu) =>
                    Calls.Match(value, positive => new Sampling(cpu, positive), other => new Sampling(cpu, 0));

                public static Sampling Switch(int value, double cpu) =>
                    value switch
                    {
                        0 => new Sampling(cpu, 0),
                        _ => new Sampling(cpu, value),
                    };
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_NamedValuesAboveTheCall_Allows()
    {
        const string code = """
            public static class Sampler
            {
                public static KeepSampling Keep(double cpu, int count, IReadOnlyList<string> actions)
                {
                    var next = new Sampling(cpu, count);
                    return new KeepSampling(next, actions);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_FluentChainAsStatement_Allows()
    {
        const string code = """
            public static class Naming
            {
                public static void Run(string name, IEnumerable<int> items)
                {
                    var serviceName = ServiceName.Parse(name).OrThrow();
                    var doubled = items.Where(item => item > 0).Select(item => item * 2);
                    Calls.Use(serviceName, doubled);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ConstructionsInNamedCollection_Allows()
    {
        const string code = """
            public static class Sampler
            {
                public static StopSampling Stop(ProcessId pid, string error)
                {
                    IReadOnlyList<object> actions = [new LogReadFailed(pid, error)];
                    return new StopSampling(actions);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_AttributeArguments_Allows()
    {
        const string code = """
            public static class Settings
            {
                [Obsolete(nameof(Settings) + " is old", false)]
                [DefaultValue(typeof(int), "5")]
                public static int Interval => 5;
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_IndexerArgument_Allows()
    {
        // The rule names calls, constructions and initialisers; an indexer's argument isn't checked.
        const string code = """
            public static class Lookup
            {
                public static int Find(IReadOnlyList<int> items) => items[Calls.Next()];
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }
}
