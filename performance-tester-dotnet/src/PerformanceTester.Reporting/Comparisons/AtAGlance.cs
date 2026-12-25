using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "At a Glance" table: one row per run, with the measures a reader weighs against each other (speed,
/// CPU, memory, warmup), each with the place it took in its own ranked table. It awards no medal of its own: it puts the
/// trade-offs side by side, so the rows are sorted by service name, not by any one measure.
/// </summary>
internal static class AtAGlance
{
    private static readonly IReadOnlyList<string> Notes =
    [
        "Each value is the one its own table ranks, with the place it took there: #1 is the best, and runs within each other's noise share a place, so the places run 1, 1, 2. A run that isn't ranked (marked in its name) shows its value without a place, and so does a warmup lost marked !, which its table doesn't rank. No stack wins every column: the table shows what each one gives up for what it gets.",
    ];

    /// <summary>The section's lines.</summary>
    /// <param name="runs">The runs compared, at least one.</param>
    public static IReadOnlyList<string> Render(IReadOnlyList<RunMetrics> runs)
    {
        IReadOnlyList<Column> columns =
        [
            Tables.Process,
            PlaceColumn(runs, "Events/s", run => run.Events.AvgRate, run => run.Margins.EventsRate, Medals.PlaceHighestFirst, 2),
            PlaceColumn(runs, "Read calls/s", run => run.Api.AvgRate, run => run.Margins.ApiRate, Medals.PlaceHighestFirst, 2),
            PlaceColumn(runs, "Write calls/s", run => run.WriteApi.AvgRate, run => run.Margins.WriteApiRate, Medals.PlaceHighestFirst, 2),
            PlaceColumn(runs, "CPU ms/event", run => run.CpuMsPerEvent, run => run.Margins.CpuMsPerEvent, Medals.PlaceLowestFirst, 3),
            PlaceColumn(runs, "CPU ms/call", run => run.CpuMsPerCall, run => run.Margins.CpuMsPerCall, Medals.PlaceLowestFirst, 3),
            PlaceColumn(runs, "CPU ms/write", run => run.CpuMsPerWrite, run => run.Margins.CpuMsPerWrite, Medals.PlaceLowestFirst, 3),
            PlaceColumn(runs, "Peak Memory (MiB)", run => run.PeakMemory, run => run.PeakMemoryMargin, Medals.PlaceLowestFirst, 2),
            PlaceColumn(runs, "Warmup lost (s)", run => run.WarmupLostSeconds, run => run.WarmupLostMarginSeconds, Medals.PlaceLowestFirst, 2, run => run.IsWarmupLostRanked),
        ];
        var table = new Table(
            "## At a Glance (sorted by service - each value with its place in its own table)",
            columns,
            ordered => ordered.OrderBy(run => run.Report.MonitoredProcess.Name, StringComparer.Ordinal),
            Notes);
        return MarkdownTable.Render(table, runs);
    }

    /// <summary>
    /// A plain column whose cells are <paramref name="measure"/> with <paramref name="decimals"/> decimals and the place
    /// the run takes on the podium <paramref name="rank"/> builds from the ranked runs: <c>522.82 #1</c>. A run for
    /// which <paramref name="ranks"/> is false (when given) takes no place, and its value is marked <c>!</c>.
    /// </summary>
    private static Column.Plain PlaceColumn(
        IReadOnlyList<RunMetrics> runs,
        string header,
        Func<RunMetrics, Option<double>> measure,
        Func<RunMetrics, Option<double>> margin,
        Func<IEnumerable<Estimate>, Podium> rank,
        int decimals,
        Func<RunMetrics, bool>? ranks = null)
    {
        var fit = ranks ?? (_ => true);
        var ranked = runs.Where(run => run.IsRanked && fit(run)).Choose(run => ToEstimate(run, measure, margin));
        var podium = rank(ranked);
        return new Column.Plain(header, run => FormatCell(run, measure, margin, podium, decimals, fit));
    }

    private static string FormatCell(
        RunMetrics run,
        Func<RunMetrics, Option<double>> measure,
        Func<RunMetrics, Option<double>> margin,
        Podium podium,
        int decimals,
        Func<RunMetrics, bool> fit)
    {
        var estimate = ToEstimate(run, measure, margin);
        return estimate.Match(measured => FormatMeasuredCell(run, measured.Value, podium, decimals, fit), unmeasured => "N/A");
    }

    private static string FormatMeasuredCell(RunMetrics run, Estimate estimate, Podium podium, int decimals, Func<RunMetrics, bool> fit)
    {
        var text = Formatting.FormatNumber(estimate.Value, decimals);
        if (!fit(run))
        {
            return $"{text}!";
        }

        if (!run.IsRanked)
        {
            return text;
        }

        var place = podium.Placings.Where(placing => placing.Estimate == estimate).Select(placing => placing.Place + 1).FirstOrDefault();
        return place == 0 ? text : $"{text} #{Formatting.FormatCount(place)}";
    }

    private static Option<Estimate> ToEstimate(RunMetrics run, Func<RunMetrics, Option<double>> measure, Func<RunMetrics, Option<double>> margin)
    {
        var value = measure(run);
        var spread = margin(run);
        return value.Select(measured => new Estimate(measured, spread));
    }
}
