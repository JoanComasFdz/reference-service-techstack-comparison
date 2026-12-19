namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// The part of a run whose resource samples the summaries cover: from the start of the event test to the end of the
/// last API test (the write API test, when the run has one). The monitors start a few seconds before the events are published and stop a few seconds after the API
/// test, while the service is idle; averaging those samples in would pull every average down.
/// </summary>
internal static class MeasuredWindow
{
    /// <summary>
    /// The samples of <paramref name="samples"/> taken inside <paramref name="report"/>'s measured window, by
    /// <paramref name="elapsedSeconds"/>. All of them when none is inside: a report without phase times still has a
    /// summary.
    /// </summary>
    public static IReadOnlyList<T> Samples<T>(TestReport report, IReadOnlyList<T> samples, Func<T, double> elapsedSeconds)
    {
        var start = report.PhaseTimestamps.Phase1Start;
        var end = report.PhaseTimestamps.Phase4End ?? report.PhaseTimestamps.Phase3End;
        var inside = samples.Where(sample => elapsedSeconds(sample) >= start && elapsedSeconds(sample) <= end).ToList();
        return inside.Count == 0 ? samples : inside;
    }
}
