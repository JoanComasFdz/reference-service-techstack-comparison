namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// One of the comparison's tables: its heading, its columns, the order of its rows (best first), and the notes below
/// it.
/// </summary>
internal sealed record Table(
    string Heading,
    IReadOnlyList<Column> Columns,
    Func<IEnumerable<RunMetrics>, IEnumerable<RunMetrics>> Order,
    IReadOnlyList<string> Notes);
