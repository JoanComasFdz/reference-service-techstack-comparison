using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Summaries;

/// <summary>
/// The part of a run whose resource samples the summaries cover: from the start of the event test to the end of the
/// last API test (the write API test, when the run has one). The monitors start about a second before the events are
/// published, while the later monitors wait for their first samples, and the service is idle then; averaging those
/// samples in would pull every average down. Reports written before the monitors stopped at the end of the write API
/// test also hold idle samples after it.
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
