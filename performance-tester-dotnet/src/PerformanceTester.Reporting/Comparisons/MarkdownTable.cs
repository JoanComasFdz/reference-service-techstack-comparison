using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Writes a <see cref="Table"/> of runs as Markdown lines.
/// </summary>
internal static class MarkdownTable
{
    /// <summary>
    /// The heading, the header and its separator, one row per run (sorted as the table says, numbered from 1, ranked
    /// values with their medal), then the notes; a blank line after the heading, after the rows and after each note.
    /// A run that isn't ranked (<see cref="RunMetrics.IsRanked"/>: aborted, or failing too many requests) gets no medal,
    /// takes no place on a podium, and comes last in a table that ranks.
    /// </summary>
    public static IReadOnlyList<string> Render(Table table, IReadOnlyList<RunMetrics> runs)
    {
        var ranks = table.Columns.Any(column => column is Column.Ranked);
        var ordered = table.Order(runs);
        var sorted = ranks ? ordered.OrderBy(run => !run.IsRanked).ToList() : ordered.ToList();
        var headers = table.Columns.Select(ReadHeader).Prepend("#").ToList();
        var header = FormatRow(headers);
        var separator = DrawSeparator(headers);
        var columns = table.Columns.Select(column => FormatCells(column, sorted)).ToList();
        var rows = sorted.Select((_, index) => FormatNumberedRow(index, columns));
        var notes = table.Notes.SelectMany(note => new[] { note, string.Empty });
        return [table.Heading, string.Empty, header, separator, .. rows, string.Empty, .. notes];
    }

    private static string ReadHeader(Column column) => column.Match(plain => plain.Header, ranked => ranked.Header);

    /// <summary>One run of dashes per header, as wide as the header and its two spaces.</summary>
    private static string DrawSeparator(IEnumerable<string> headers)
    {
        var dashes = headers.Select(header => new string('-', header.Length + 2));
        var joined = string.Join("|", dashes);
        return $"|{joined}|";
    }

    /// <summary>Each run's cell in <paramref name="column"/>, in the runs' order.</summary>
    private static IReadOnlyList<string> FormatCells(Column column, IReadOnlyList<RunMetrics> runs) =>
        column.Match(
            plain => runs.Select(plain.Text).ToList(),
            ranked => FormatRankedCells(ranked, runs));

    private static IReadOnlyList<string> FormatRankedCells(Column.Ranked column, IReadOnlyList<RunMetrics> runs)
    {
        var complete = runs.Where(run => run.IsRanked && IsRankedIn(column, run)).Choose(run => ToEstimate(column, run));
        var podium = column.Rank(complete);
        return runs.Select(run => FormatRankedCell(column, run, podium)).ToList();
    }

    private static string FormatRankedCell(Column.Ranked column, RunMetrics run, Podium podium)
    {
        var estimate = ToEstimate(column, run);
        return estimate.Match(measured => FormatMeasuredCell(column, run, measured.Value, podium), unmeasured => "N/A");
    }

    private static string FormatMeasuredCell(Column.Ranked column, RunMetrics run, Estimate estimate, Podium podium)
    {
        var text = FormatEstimate(column, estimate);
        if (!IsRankedIn(column, run))
        {
            return $"{text}!";
        }

        return run.IsRanked ? Medals.Award(text, estimate, podium) : text;
    }

    /// <summary>Whether <paramref name="column"/> ranks <paramref name="run"/>'s value (<see cref="Column.Ranked.Ranks"/>).</summary>
    private static bool IsRankedIn(Column.Ranked column, RunMetrics run) => column.Ranks?.Invoke(run) ?? true;

    /// <summary>The run's value in <paramref name="column"/>, with its margin; none when it wasn't measured.</summary>
    private static Option<Estimate> ToEstimate(Column.Ranked column, RunMetrics run)
    {
        var value = column.Value(run);
        var margin = column.Margin(run);
        return value.Select(measured => new Estimate(measured, margin));
    }

    /// <summary>
    /// The value, and its margin when it has one: in percent of it, <c>1608.45 ±2.3%</c>, or in its unit,
    /// <c>0.12 ±0.85</c> (<see cref="Column.Ranked.AbsoluteMargin"/>); <c>1608.45 ±?</c> when the margin is unknown.
    /// </summary>
    private static string FormatEstimate(Column.Ranked column, Estimate estimate)
    {
        var value = column.Text(estimate.Value);
        return estimate.Margin.Match(known => FormatKnownMargin(column, estimate.Value, value, known.Value), unknown => $"{value} ±?");
    }

    private static string FormatKnownMargin(Column.Ranked column, double estimate, string value, double margin)
    {
        if (column.AbsoluteMargin)
        {
            return margin > 0 ? $"{value} ±{column.Text(margin)}" : value;
        }

        var percent = margin / Math.Abs(estimate) * 100;
        if (margin <= 0 || !double.IsFinite(percent))
        {
            return value;
        }

        var shown = Formatting.FormatNumber(percent, 1);
        return $"{value} ±{shown}%";
    }

    private static string FormatNumberedRow(int index, IReadOnlyList<IReadOnlyList<string>> columns)
    {
        var number = Formatting.FormatCount(index + 1);
        var cells = columns.Select(column => column[index]).Prepend(number);
        return FormatRow(cells);
    }

    private static string FormatRow(IEnumerable<string> cells)
    {
        var joined = string.Join(" | ", cells);
        return $"| {joined} |";
    }
}
