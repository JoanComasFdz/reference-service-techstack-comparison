namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "Performance Highlights": the best run on four measures, and on the write API's throughput when a
/// run has a write test. A tie goes to the run that comes first. Stability (CV%) is not a highlight: a slower service varies less, so "most stable" rewarded the slowest one.
/// </summary>
internal static class Highlights
{
    /// <summary>The section's lines.</summary>
    /// <param name="runs">The runs compared, one per report in <see cref="ValueObjects.ReportsToCompare"/>, so at least one.</param>
    /// <remarks>
    /// A run without a value (NaN: its monitor collected no sample) can't take a highlight, and neither can a run that
    /// isn't ranked (<see cref="RunMetrics.IsRanked"/>: aborted, or failing too many requests); when no run is left,
    /// the line says "not measured".
    /// </remarks>
    public static IReadOnlyList<string> Lines(IReadOnlyList<RunMetrics> runs)
    {
        var fastestEvents = Best(runs, run => run.Events.AvgRate, Highest, "Fastest Event Processing", " events/s");
        var fastestApi = Best(runs, run => run.Api.AvgRate, Highest, "Fastest API Throughput", " calls/s");
        var lowestCpu = Best(runs, run => run.AverageCpu, Lowest, "Lowest Average CPU Usage", "%");
        var lowestMemory = Best(runs, run => run.PeakMemory, Lowest, "Lowest Peak Memory Usage", " MiB");
        var writeApi = FastestWriteApi(runs);
        return
        [
            "## Performance Highlights",
            string.Empty,
            fastestEvents,
            fastestApi,
            .. writeApi,
            lowestCpu,
            lowestMemory,
            string.Empty,
        ];
    }

    private static IReadOnlyList<string> FastestWriteApi(IReadOnlyList<RunMetrics> runs)
    {
        var written = runs.Where(run => run.Report.Results.Phase4WriteApi is not null).ToList();
        if (written.Count == 0)
        {
            return [];
        }

        return [Best(written, run => run.WriteApi.AvgRate, Highest, "Fastest Write API Throughput", " calls/s")];
    }

    /// <summary>
    /// The highlight line for the best run on <paramref name="measure"/>, among the runs that have a value (not NaN).
    /// </summary>
    private static string Best(
        IReadOnlyList<RunMetrics> runs,
        Func<RunMetrics, double> measure,
        Func<IReadOnlyList<RunMetrics>, Func<RunMetrics, double>, RunMetrics> pick,
        string title,
        string unit)
    {
        var measured = runs.Where(run => run.IsRanked && IsMeasured(run, measure)).ToList();
        if (measured.Count == 0)
        {
            return $"- **{title}:** not measured";
        }

        var best = pick(measured, measure);
        var bestValue = measure(best);
        var value = Formatting.Number(bestValue, 2);
        return $"- **{title}:** {best.Report.MonitoredProcess.Name} - {value}{unit}";
    }

    private static bool IsMeasured(RunMetrics run, Func<RunMetrics, double> measure)
    {
        var value = measure(run);
        return !double.IsNaN(value);
    }

    private static RunMetrics Highest(IReadOnlyList<RunMetrics> runs, Func<RunMetrics, double> measure) =>
        runs.OrderByDescending(measure).First();

    private static RunMetrics Lowest(IReadOnlyList<RunMetrics> runs, Func<RunMetrics, double> measure) =>
        runs.OrderBy(measure).First();
}
