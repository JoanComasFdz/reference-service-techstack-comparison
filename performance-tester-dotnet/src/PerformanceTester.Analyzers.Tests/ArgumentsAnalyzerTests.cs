namespace PerformanceTester.Analyzers.Tests;

/// <summary>
/// One test per shape the Arguments rule flags or allows, mostly with the rule's own examples
/// (docs/coding-guidelines/project-rules.md#arguments).
/// </summary>
public class ArgumentsAnalyzerTests
{
    private const string ObjectCreation = "an object creation";
    private const string CallResult = "a call's result";
    private const string Chain = "a chain of calls";
    private const string CallUnderOperator = "an operator over a call's result";
    private const string Collection = "a collection built inline";
    private const string ImpureValue = "built from a value that changes on every read (a new Guid, the clock, a random number)";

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

        await ArgumentsVerifier.ReportsAsync(code, Chain);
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
    public async Task Analyze_ShortLambdaCallingSimpleMember_Allows()
    {
        const string code = """
            public static class Naming
            {
                public static IEnumerable<ServiceName> Clean(IEnumerable<string> candidates) =>
                    candidates.Select(candidate => new ServiceName(candidate.Trim()));
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_ShortLambdaCallingMemberOfAnElement_Allows()
    {
        const string code = """
            public static class Pairs
            {
                public static IEnumerable<KeyValuePair<string, string>> Of(IEnumerable<string[]> lines) =>
                    lines.Select(parts => KeyValuePair.Create(parts[0].Trim(), parts[1]));
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_LambdaPassingItsParameterToAStaticCall_Reports()
    {
        const string code = """
            public static class Files
            {
                public static IEnumerable<string> Main(IEnumerable<string> paths) =>
                    paths.Where(path => IsMain({|#0:System.IO.Path.GetFileName(path)|}));

                private static bool IsMain(string? fileName) => fileName is not null;
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_LambdaChainOnItsParameter_Reports()
    {
        const string code = """
            public static class Help
            {
                public static IEnumerable<int> Read(IEnumerable<string> lines) =>
                    lines.Select(line => Count({|#0:line.Trim().Split(' ')|}));

                private static int Count(string[] words) => words.Length;
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Chain);
    }

    [Fact]
    public async Task Analyze_LambdaCallingADelegateOnItsParameter_Reports()
    {
        const string code = """
            public static class Tracking
            {
                public static IEnumerable<Sampling> Advance(IEnumerable<Observation> active, Func<double, int> decide) =>
                    active.Select(observation => new Sampling(observation.Cpu, {|#0:decide(observation.Cpu)|}));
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
    public async Task Analyze_CallUnderCast_Reports()
    {
        const string code = """
            public static class Retry
            {
                public static int AttemptsWithin(TimeSpan timeout, TimeSpan interval) =>
                    Math.Max(1, {|#0:(int)Math.Ceiling(timeout / interval)|});
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_CallUnderCoalesce_Reports()
    {
        const string code = """
            public static class Json
            {
                public static void Read(string? text)
                {
                    Calls.UseText({|#0:text?.Trim() ?? string.Empty|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_CallUnderConditionalOperator_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:value > 0 ? Calls.Next() : 0|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_ConstructionsUnderConditionalOperator_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:value > 0 ? new ProcessId(1) : new ProcessId(2)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_ConstructionUnderCoalesce_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(ProcessId? id)
                {
                    Calls.Use({|#0:id ?? new ProcessId(1)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ObjectCreation);
    }

    [Fact]
    public async Task Analyze_CollectionUnderCoalesce_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(IReadOnlyList<int>? items)
                {
                    Calls.UseList({|#0:items ?? [1, 2]|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Collection);
    }

    [Fact]
    public async Task Analyze_OperatorOverSimpleValues_Allows()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(ProcessId? id, ProcessId fallback, IReadOnlyList<int>? items)
                {
                    Calls.Use(id ?? fallback);
                    Calls.UseList(items ?? []);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_SwitchExpressionWhoseArmCalls_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:value switch
                    {
                        0 => Calls.Next(),
                        _ => value,
                    }|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_SwitchExpressionWhoseWhenClauseCalls_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:value switch
                    {
                        _ when value > Calls.Next() => 1,
                        _ => 0,
                    }|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_SwitchExpressionOverSimpleValues_Allows()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value, int other)
                {
                    Calls.Use(value switch
                    {
                        0 => other,
                        _ => value,
                    });
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_WithExpressionThatCalls_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(ServiceName name)
                {
                    Calls.Use({|#0:name with { Value = name.Value.Trim() }|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_WithExpressionOverSimpleValues_Allows()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(ServiceName name, string value)
                {
                    Calls.Use(name with { Value = value });
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_CheckedCallUnderOperator_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:checked(Calls.Next() + 1)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_CheckedCall_ReportsTheCall()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(int value)
                {
                    Calls.Use({|#0:checked(Calls.Next())|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_QueryExpression_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(IReadOnlyList<int> items)
                {
                    Calls.Use({|#0:from item in items where item > 0 select item|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Chain);
    }

    [Fact]
    public async Task Analyze_QueryExpressionUnderOperator_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(IReadOnlyList<int>? items)
                {
                    Calls.Use({|#0:items ?? from item in new[] { 1 } select item|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_ConditionWithCallsOutsideAssert_Reports()
    {
        const string code = """
            public static class Simple
            {
                public static void Run(string message)
                {
                    Calls.Use({|#0:message.Contains("timeout") || message.Contains("Timeout")|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallUnderOperator);
    }

    [Fact]
    public async Task Analyze_CallsInInterpolation_Allows()
    {
        const string code = """
            public static class Messages
            {
                public static void Show(string output, IEnumerable<string> failed)
                {
                    Calls.UseText($"The query printed '{output.Trim()}': {string.Join(", ", failed)}");
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_CallArgumentsInsideInterpolation_Allows()
    {
        const string code = """
            public static class Messages
            {
                public static void Show(IEnumerable<Observation> received)
                {
                    var text = $"received: {string.Join(", ", received.Select(observation => observation.GetType().Name))}";
                    Calls.UseText($"names: {string.Join(", ", received.Select(observation => observation.Cpu))}");
                    Calls.UseText(text);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_NewGuidInsideInterpolationOutsideArgument_Reports()
    {
        const string code = """
            public static class Folders
            {
                public static string Name() => $"results-{string.Concat({|#0:Guid.NewGuid()|})}";
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_CallsInStringConcatenation_Allows()
    {
        const string code = """
            public static class Messages
            {
                public static void Show(string title, double rate)
                {
                    Calls.UseText($"{title}\n" + "Mode: " + Math.Round(rate).ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_NewGuidInInterpolation_Reports()
    {
        const string code = """
            public static class Scripts
            {
                public static string PathIn(string folder) =>
                    System.IO.Path.Combine(folder, {|#0:$"k6-script-{Guid.NewGuid():N}.js"|});
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_ClockInStringConcatenation_Reports()
    {
        const string code = """
            public static class Messages
            {
                public static void Send()
                {
                    Calls.UseText({|#0:"{\"timestamp\":\"" + DateTimeOffset.UtcNow.ToString("o") + "\"}"|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_RunClockReadInsideAnArgument_Reports()
    {
        const string code = """
            public static class RunClock
            {
                public static DateTimeOffset UtcNow => DateTimeOffset.UnixEpoch;
            }

            public static class Phases
            {
                public static void End()
                {
                    Calls.Stamp({|#0:RunClock.UtcNow.AddSeconds(1)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_NewGuidAsArgument_Reports()
    {
        const string code = """
            public static class Folders
            {
                public static void Create()
                {
                    Calls.Use({|#0:Guid.NewGuid()|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_RandomInOperator_Reports()
    {
        const string code = """
            public static class Devices
            {
                public static void Pick()
                {
                    Calls.Use({|#0:Random.Shared.Next(1, 999) + 1|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, ImpureValue);
    }

    [Fact]
    public async Task Analyze_ClockPropertyAsItIs_Allows()
    {
        const string code = """
            public static class Samples
            {
                public static void Take()
                {
                    Calls.Stamp(DateTimeOffset.UtcNow);
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_TimeSpanFromLiteral_Allows()
    {
        const string code = """
            public static class Waits
            {
                public static void Run()
                {
                    Calls.Use(TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(-1));
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_TimeSpanFromVariable_Reports()
    {
        const string code = """
            public static class Waits
            {
                public static void Run(double seconds)
                {
                    Calls.Use({|#0:TimeSpan.FromSeconds(seconds)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_OtherCallWithLiterals_Reports()
    {
        const string code = """
            public static class Dates
            {
                public static void Run(DateTime start)
                {
                    Calls.Use({|#0:start.AddSeconds(60)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_InsideBuilderChain_Allows()
    {
        const string code = """
            public static class Reports
            {
                public static void Run(DateTime date)
                {
                    Calls.Use(new ReportBuilder(date.AddSeconds(20))
                        .WithSystemInfo(SystemInfoBuilder.CreateDefault())
                        .WithResults(new Results(Calls.Next()))
                        .Build());
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_StaticBuilderCallAsArgument_Allows()
    {
        const string code = """
            public static class Reports
            {
                public static void Run()
                {
                    Calls.Use(SystemInfoBuilder.CreateDefault());
                }
            }
            """;

        await ArgumentsVerifier.AllowsAsync(code);
    }

    [Fact]
    public async Task Analyze_VariableNamedBuilder_Reports()
    {
        const string code = """
            public static class Reports
            {
                public static void Run(ReportBuilder builder)
                {
                    Calls.Use({|#0:builder.Build()|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, CallResult);
    }

    [Fact]
    public async Task Analyze_ChainInAssertInTests_Allows()
    {
        const string code = """
            public static class ReportFilesTests
            {
                public static void Check(System.Text.Json.JsonElement main)
                {
                    Assert.Equal(100.0, main.GetProperty("results").GetProperty("success_percentage").GetDouble());
                }
            }
            """;

        await ArgumentsVerifier.AllowsInTestsAsync(code);
    }

    [Fact]
    public async Task Analyze_ChainInAssertInProduction_Reports()
    {
        const string code = """
            public static class ReportFiles
            {
                public static void Check(System.Text.Json.JsonElement main)
                {
                    Assert.Equal(100.0, {|#0:main.GetProperty("results").GetDouble()|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsAsync(code, Chain);
    }

    [Fact]
    public async Task Analyze_ChainOutsideAssertInTests_Reports()
    {
        const string code = """
            public static class ChartTests
            {
                public static void Check(IEnumerable<int> heights)
                {
                    Calls.Use({|#0:heights.Take(2).Select(height => height * 2)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsInTestsAsync(code, Chain);
    }

    [Fact]
    public async Task Analyze_ConditionInAssertInTests_Allows()
    {
        const string code = """
            public static class ContractTests
            {
                public static void Check(double average, string name, string message)
                {
                    Assert.True(Math.Abs(average - 827.6) < 0.1);
                    Assert.False(!name.Contains('_'));
                    Assert.True(message.Contains("timeout") || message.Contains("Timeout"));
                }
            }
            """;

        await ArgumentsVerifier.AllowsInTestsAsync(code);
    }

    [Fact]
    public async Task Analyze_SingleCallAsAssertCondition_Allows()
    {
        const string code = """
            public static class NamingTests
            {
                public static void Check(string name)
                {
                    Assert.True(name.StartsWith("Perf", StringComparison.Ordinal));
                }
            }
            """;

        await ArgumentsVerifier.AllowsInTestsAsync(code);
    }

    [Fact]
    public async Task Analyze_ActInsideAssertEqualInTests_Reports()
    {
        const string code = """
            public static class ReadingsTests
            {
                public static void Check(double cpu)
                {
                    Assert.Equal(2.0, {|#0:Math.Round(cpu, 2)|});
                }
            }
            """;

        await ArgumentsVerifier.ReportsInTestsAsync(code, CallResult);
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
