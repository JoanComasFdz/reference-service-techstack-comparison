namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Which runs can be ranked against each other: those measured with the same settings (events, API duration, API
/// workers, warmup mode and limits), on the same machine (CPU, cores, memory, platform) and by the same tester (its commit). The
/// reference is the largest group of runs that share all of them, the one with the latest run on a tie. A run outside
/// it is shown, but not ranked, with what differs (<see cref="RunMetrics.Differences"/>).
/// </summary>
internal static class Comparability
{
    private const string NotRecorded = "not recorded";

    /// <summary>
    /// <paramref name="runs"/>, in the same order, each with what differs from the reference group; nothing for the
    /// runs in it.
    /// </summary>
    public static IReadOnlyList<RunMetrics> Mark(IReadOnlyList<RunMetrics> runs)
    {
        var reference = FindReference(runs);
        return runs.Select(run => MarkDifferences(run, reference)).ToList();
    }

    /// <summary>What a run must share with the others, in the order the differences are listed.</summary>
    public static IReadOnlyList<Setting> ListSettings(TestReport report)
    {
        var configuration = report.Configuration;
        var system = report.System;
        var events = Formatting.FormatCount(configuration.NumEvents);
        var workers = Formatting.FormatCount(configuration.ApiConcurrentWorkers);
        var warmup = report.Results.Phase0Warmup?.Mode ?? NotRecorded;
        var warmupEvents = FormatCountOrNotRecorded(configuration.WarmupEvents);
        var warmupApiCalls = FormatCountOrNotRecorded(configuration.WarmupApiCalls);
        var tester = ReadTesterCommit(report.TesterVersion);
        var cores = Formatting.FormatCount(system.Cpu.LogicalProcessors);
        var memory = system.Ram is null ? NotRecorded : Formatting.FormatNumber(system.Ram.TotalGb, 0);
        var platform = $"{system.Os} {system.OsRelease} {system.WslVersion}".Trim();
        return
        [
            new Setting("events", events),
            new Setting("API duration", configuration.ApiDuration),
            new Setting("API workers", workers),
            new Setting("warmup", warmup),
            new Setting("warmup events", warmupEvents),
            new Setting("warmup API calls", warmupApiCalls),
            new Setting("tester", tester),
            new Setting("CPU", system.Cpu.Model),
            new Setting("cores", cores),
            new Setting("memory (GB)", memory),
            new Setting("platform", platform),
        ];
    }

    /// <summary>
    /// The commit the tester was built from, short: the part of its version after the <c>+</c>, cut to 7 characters;
    /// the whole version when it has none.
    /// </summary>
    public static string ReadTesterCommit(string? testerVersion)
    {
        if (string.IsNullOrWhiteSpace(testerVersion))
        {
            return NotRecorded;
        }

        var plus = testerVersion.IndexOf('+', StringComparison.Ordinal);
        if (plus < 0)
        {
            return testerVersion;
        }

        var commit = testerVersion[(plus + 1)..];
        return commit.Length > 7 ? commit[..7] : commit;
    }

    private static string FormatCountOrNotRecorded(int? count) => count is { } value ? Formatting.FormatCount(value) : NotRecorded;

    /// <summary>The settings of the largest group of runs that share them all; of the latest run on a tie.</summary>
    private static IReadOnlyList<Setting> FindReference(IReadOnlyList<RunMetrics> runs)
    {
        var groups = runs.Select(run => run.Report).GroupBy(ToKey);
        var largest = groups
            .OrderByDescending(group => group.Count())
            .ThenByDescending(group => group.Max(report => report.TestDate))
            .First();
        var first = largest.First();
        return ListSettings(first);
    }

    private static string ToKey(TestReport report)
    {
        var settings = ListSettings(report);
        var values = settings.Select(setting => setting.Value);
        return string.Join('\n', values);
    }

    private static RunMetrics MarkDifferences(RunMetrics run, IReadOnlyList<Setting> reference)
    {
        var settings = ListSettings(run.Report);
        var differences = settings.Zip(reference, DescribeDifference).OfType<string>().ToList();
        return run with { Differences = differences };
    }

    /// <summary>"events 100 (the others 10000)" when the run's value differs from the reference's; otherwise null.</summary>
    private static string? DescribeDifference(Setting run, Setting reference)
    {
        return run.Value == reference.Value ? null : $"{run.Name} {run.Value} (the others {reference.Value})";
    }
}
