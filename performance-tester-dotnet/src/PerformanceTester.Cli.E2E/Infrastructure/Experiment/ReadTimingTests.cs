using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using PerformanceTester.Cli.E2E.Infrastructure.Shell;
using PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;
using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Experiment;

// B4 experiment: do the E2E reads wait on anything? Not a scenario, not for merging.
public sealed class ReadTimingTests(ITestOutputHelper output) : BaseE2E(output)
{
    private const int Calls = 2000;
    private readonly ITestOutputHelper _output = output;

    [Fact]
    public async Task Measure_AfterATestRun_EachRead()
    {
        await ReferenceService.IsRunningAsync();
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        var cli = Terminal.PerformanceTester;
        MeasureSync("ConfigurationTable.Read", () => cli.ConfigurationTable.Read());
        MeasureSync("ResultsTable.Read", () => cli.ResultsTable.Read());
        MeasureSync("Messages.Read", () => cli.Messages.Read());
        MeasureSync("Exit.Read", () => cli.Exit.Read());
        MeasureSync("ResultsFolder.Read", () => ResultsFolder.Read());
        await MeasureAsync("ResultsFolder.ReadContainerMetricsAsync (File.ReadAllTextAsync)", () => ResultsFolder.ReadContainerMetricsAsync());
        MeasureSync("Directory.GetFiles alone", () => Directory.GetFiles(ResultsFolder.Path));
    }

    [Fact]
    public async Task Measure_AfterHelp_HelpRead()
    {
        var help = new Option.Help();
        await Terminal.PerformanceTester.RunAsync(help);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();
        MeasureSync("Help.Read", () => Terminal.PerformanceTester.Help.Read());
    }

    // Can a read see the output before it is all in? HasFinished (what the reads check) against WaitUntilFinishedAsync.
    [Fact]
    public async Task Count_LinesAtExitAndAfterTheWait()
    {
        var cliPath = typeof(PerformanceTesterCli).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "PerformanceTesterCliPath").Value!;
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var env = new Dictionary<string, string>();
        var silent = new SilentOutput();
        var short_ = 0;
        const int runs = 30;
        for (var i = 0; i < runs; i++)
        {
            string[] arguments = ["--help"];
            var folder = Path.GetTempPath();
            await using var run = CliRun.Start(dotnet, cliPath, arguments, folder, env, silent);
            while (!run.HasFinished)
            {
                await Task.Yield();
            }

            var atExit = run.Lines.Count;
            await run.WaitUntilFinishedAsync();
            var afterWait = run.Lines.Count;
            if (atExit < afterWait)
            {
                short_++;
            }

            _output.WriteLine($"run {i}: {atExit} lines when HasFinished turned true, {afterWait} after WaitUntilFinishedAsync");
        }

        _output.WriteLine($"RESULT: {short_} of {runs} runs had fewer lines at exit than after the wait");
    }

    private async Task MeasureAsync<T>(string name, Func<Task<T>> read)
    {
        for (var i = 0; i < 20; i++)
        {
            await read();
        }

        var completed = 0;
        var sameThread = 0;
        var ticks = new List<long>(Calls);
        for (var i = 0; i < Calls; i++)
        {
            var thread = Environment.CurrentManagedThreadId;
            var start = Stopwatch.GetTimestamp();
            var task = read();
            var end = Stopwatch.GetTimestamp();
            var took = end - start;
            ticks.Add(took);
            if (task.IsCompleted)
            {
                completed++;
            }

            await task;
            if (Environment.CurrentManagedThreadId == thread)
            {
                sameThread++;
            }
        }

        Report(name, ticks, $"task already completed when returned: {completed}/{Calls}; same thread after await: {sameThread}/{Calls}");
    }

    private void MeasureSync<T>(string name, Func<T> read)
    {
        var ticks = new List<long>(Calls);
        for (var i = 0; i < Calls; i++)
        {
            var start = Stopwatch.GetTimestamp();
            read();
            var end = Stopwatch.GetTimestamp();
            var took = end - start;
            ticks.Add(took);
        }

        Report(name, ticks, "synchronous");
    }

    private void Report(string name, List<long> ticks, string note)
    {
        var micro = ticks.Select(t => t * 1_000_000.0 / Stopwatch.Frequency).Order().ToList();
        _output.WriteLine($"RESULT {name}: median {micro[micro.Count / 2]:F1} µs, p99 {micro[(int)(micro.Count * 0.99)]:F1} µs, max {micro[^1]:F1} µs; {note}");
    }

    private sealed class SilentOutput : ITestOutputHelper
    {
        public void WriteLine(string message)
        {
        }

        public void WriteLine(string format, params object[] args)
        {
        }
    }
}
