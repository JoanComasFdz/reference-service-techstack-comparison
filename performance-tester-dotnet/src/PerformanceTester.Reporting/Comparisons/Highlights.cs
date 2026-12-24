namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "Performance Highlights": the best run on five measures (event and API throughput, the CPU time per
/// event and per API call, and peak memory), on the write API's throughput and CPU time per write call when a run has a
/// write test, and on the
/// time the warmup lost before full speed when a run recorded it. Runs within
/// the noise of the best one share its medal (<see cref="Medals"/>), so the line names them as tied. Stability (CV%) is
/// not a highlight: a slower service varies less, so "most stable" rewarded the slowest one. Nor is CPU %, for the same
/// reason: a fixed-duration test gives a faster service more work, so its CPU % is higher.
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
    public static IReadOnlyList<string> Render(IReadOnlyList<RunMetrics> runs)
    {
        var fastestEvents = DescribeBest(runs, run => run.Events.AvgRate, run => run.Margins.EventsRate, Medals.PlaceHighestFirst, "Fastest Event Processing", FormatEventsPerSecond);
        var fastestApi = DescribeBest(runs, run => run.Api.AvgRate, run => run.Margins.ApiRate, Medals.PlaceHighestFirst, "Fastest API Throughput", FormatCallsPerSecond);
        var cheapestEvents = DescribeBest(runs, run => run.CpuMsPerEvent, run => run.Margins.CpuMsPerEvent, Medals.PlaceLowestFirst, "Lowest CPU per Event", FormatMilliseconds);
        var cheapestCalls = DescribeBest(runs, run => run.CpuMsPerCall, run => run.Margins.CpuMsPerCall, Medals.PlaceLowestFirst, "Lowest CPU per API Call", FormatMilliseconds);
        var lowestMemory = DescribeBest(runs, run => run.PeakMemory, run => run.PeakMemoryMargin, Medals.PlaceLowestFirst, "Lowest Peak Memory Usage", FormatMebibytes);
        var writeApi = HighlightFastestWriteApi(runs);
        var cheapestWrites = HighlightCheapestWrites(runs);
        var warmup = HighlightLeastWarmupLost(runs);
        return
        [
            "## Performance Highlights",
            string.Empty,
            fastestEvents,
            fastestApi,
            .. writeApi,
            cheapestEvents,
            cheapestCalls,
            .. cheapestWrites,
            lowestMemory,
            .. warmup,
            string.Empty,
        ];
    }

    private static IReadOnlyList<string> HighlightFastestWriteApi(IReadOnlyList<RunMetrics> runs)
    {
        var written = runs.Where(run => run.Report.Results.Phase4WriteApi is not null).ToList();
        if (written.Count == 0)
        {
            return [];
        }

        var fastest = DescribeBest(written, run => run.WriteApi.AvgRate, run => run.Margins.WriteApiRate, Medals.PlaceHighestFirst, "Fastest Write API Throughput", FormatCallsPerSecond);
        return [fastest];
    }

    private static IReadOnlyList<string> HighlightCheapestWrites(IReadOnlyList<RunMetrics> runs)
    {
        var written = runs.Where(run => run.Report.Results.Phase4WriteApi is not null).ToList();
        if (written.Count == 0)
        {
            return [];
        }

        var cheapest = DescribeBest(written, run => run.CpuMsPerWrite, run => run.Margins.CpuMsPerWrite, Medals.PlaceLowestFirst, "Lowest CPU per Write Call", FormatMilliseconds);
        return [cheapest];
    }

    private static IReadOnlyList<string> HighlightLeastWarmupLost(IReadOnlyList<RunMetrics> runs)
    {
        var recorded = runs.Where(run => !double.IsNaN(run.WarmupLostSeconds)).ToList();
        if (recorded.Count == 0)
        {
            return [];
        }

        var warmedUp = recorded.Where(run => run.IsWarmupLostRanked).ToList();
        if (warmedUp.Count == 0)
        {
            return ["- **Least Time Lost to Warmup:** not ranked (no run's warmup was steady in every part)"];
        }

        var least = DescribeBest(warmedUp, run => run.WarmupLostSeconds, run => run.WarmupLostMarginSeconds, Medals.PlaceLowestFirst, "Least Time Lost to Warmup", FormatSeconds);
        return [least];
    }

    /// <summary>
    /// The highlight line for the best run on <paramref name="measure"/> ± <paramref name="margin"/>, among the runs
    /// that have a value (not NaN), with the runs that share its place (<paramref name="rank"/>) named as tied: "within
    /// noise", or "noise unknown" when one of them has no margin (NaN, <see cref="Medals"/>). The value is written with
    /// <paramref name="text"/>.
    /// </summary>
    private static string DescribeBest(
        IReadOnlyList<RunMetrics> runs,
        Func<RunMetrics, double> measure,
        Func<RunMetrics, double> margin,
        Func<IEnumerable<Estimate>, Podium> rank,
        string title,
        Func<double, string> text)
    {
        var measured = runs.Where(run => run.IsRanked && IsMeasured(run, measure)).ToList();
        if (measured.Count == 0)
        {
            return $"- **{title}:** not measured";
        }

        var estimates = measured.Select(run => ToEstimate(run, measure, margin)).ToList();
        var podium = rank(estimates);
        var bestEstimate = podium.Placings[0].Estimate;
        var gold = podium.Placings.Where(placing => placing.Place == 0).Select(placing => placing.Estimate).ToList();
        var winners = measured
            .Where((_, index) => gold.Contains(estimates[index]))
            .OrderBy(run => CalculateDistance(measure, run, bestEstimate))
            .ToList();
        var best = winners[0];
        var bestValue = measure(best);
        var value = text(bestValue);
        var tied = winners.Skip(1).Select(run => run.Report.MonitoredProcess.Name).ToList();
        var unknown = winners.Any(run => HasUnknownMargin(run, margin));
        var reason = unknown ? "noise unknown" : "within noise";
        var ties = tied.Count == 0 ? string.Empty : $" (tied with {string.Join(", ", tied)}: {reason})";
        return $"- **{title}:** {best.Report.MonitoredProcess.Name} - {value}{ties}";
    }

    private static double CalculateDistance(Func<RunMetrics, double> measure, RunMetrics run, Estimate best)
    {
        var gap = measure(run) - best.Value;
        return Math.Abs(gap);
    }

    private static Estimate ToEstimate(RunMetrics run, Func<RunMetrics, double> measure, Func<RunMetrics, double> margin)
    {
        var value = measure(run);
        var spread = margin(run);
        return new Estimate(value, spread);
    }

    private static bool HasUnknownMargin(RunMetrics run, Func<RunMetrics, double> margin)
    {
        var spread = margin(run);
        return double.IsNaN(spread);
    }

    private static bool IsMeasured(RunMetrics run, Func<RunMetrics, double> measure)
    {
        var value = measure(run);
        return !double.IsNaN(value);
    }

    private static string FormatEventsPerSecond(double value) => $"{Formatting.FormatNumber(value, 2)} events/s";

    private static string FormatCallsPerSecond(double value) => $"{Formatting.FormatNumber(value, 2)} calls/s";

    private static string FormatMilliseconds(double value) => $"{Formatting.FormatNumber(value, 3)} ms";

    private static string FormatSeconds(double value) => $"{Formatting.FormatNumber(value, 2)} s";

    private static string FormatMebibytes(double value) => $"{Formatting.FormatNumber(value, 2)} MiB";
}
