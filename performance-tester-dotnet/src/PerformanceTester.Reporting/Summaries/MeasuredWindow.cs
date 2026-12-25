using System.Collections.Immutable;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// The part of a run whose resource samples the summaries cover: the measured phases, from the start of the event test
/// to the end of the last API test (the write API test, when the run has one), without the pauses between them. The
/// monitors start about a second before the events are published, while the later monitors wait for their first
/// samples, and the service is idle then and in the pauses (<see cref="Orchestrator.SettleTime"/>); averaging those
/// samples in would pull every average down. Reports written before the monitors stopped at the end of the write API
/// test also hold idle samples after it.
/// </summary>
internal static class MeasuredWindow
{
    /// <summary>
    /// The samples of <paramref name="samples"/> taken inside <paramref name="report"/>'s measured phases, by
    /// <paramref name="elapsedSeconds"/>, whose whole interval lies inside them: a sample's CPU covers the time since the
    /// sample before it, so the first sample after a pause, whose interval starts in the pause, is left out. When none
    /// is inside with its interval (samples further apart than the phases are long), those taken inside; all of them when
    /// none is: a report without phase times still has a summary.
    /// </summary>
    public static IReadOnlyList<T> SelectInside<T>(TestReport report, IReadOnlyList<T> samples, Func<T, double> elapsedSeconds)
    {
        var phases = FindPhases(report).ToList();
        var inside = SelectInside(samples, elapsedSeconds, phases);
        var takenInside = inside.Count == 0 ? SelectTakenInside(samples, elapsedSeconds, phases) : inside;
        return takenInside.Count == 0 ? samples : takenInside;
    }

    /// <summary>
    /// The samples of <paramref name="samples"/> whose interval, from the sample before (when there is one) to them,
    /// lies inside one of <paramref name="windows"/>, by <paramref name="elapsedSeconds"/>. Windows that overlap or touch
    /// count as one: a sample whose interval crosses from one phase into the next, with no pause between, stays.
    /// </summary>
    public static IReadOnlyList<T> SelectInside<T>(IReadOnlyList<T> samples, Func<T, double> elapsedSeconds, IEnumerable<(double Start, double End)> windows)
    {
        var merged = MergeWindows(windows);
        var ordered = samples.OrderBy(elapsedSeconds).ToList();
        var previous = ordered.Select(sample => (double?)elapsedSeconds(sample)).Prepend(null);
        return ordered
            .Zip(previous, (sample, before) => (Sample: sample, At: elapsedSeconds(sample), Before: before))
            .Where(sample => merged.Any(window => Covers(window, sample.At, sample.Before)))
            .Select(sample => sample.Sample)
            .ToList();
    }

    /// <summary>The samples of <paramref name="samples"/> taken inside one of <paramref name="windows"/>, whatever their interval.</summary>
    private static List<T> SelectTakenInside<T>(IReadOnlyList<T> samples, Func<T, double> elapsedSeconds, IReadOnlyList<(double Start, double End)> windows) =>
        samples.Where(sample => windows.Any(window => elapsedSeconds(sample) >= window.Start && elapsedSeconds(sample) <= window.End)).ToList();

    /// <summary>When <paramref name="report"/>'s measured window starts, in seconds since the run started: the event test.</summary>
    public static double FindStart(TestReport report) => report.PhaseTimestamps.Phase1Start;

    /// <summary>When it ends: the end of the write API test, or of the read API test in a run without one.</summary>
    public static double FindEnd(TestReport report) => report.PhaseTimestamps.Phase4End ?? report.PhaseTimestamps.Phase3End;

    /// <summary>
    /// The measured phases of <paramref name="report"/>: the event test (publishing and consuming), the read API test,
    /// and the write API test when the run has one.
    /// </summary>
    public static IEnumerable<(double Start, double End)> FindPhases(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        yield return (Math.Min(phases.Phase1Start, phases.Phase2Start), Math.Max(phases.Phase1End, phases.Phase2End));
        yield return (phases.Phase3Start, phases.Phase3End);
        if (phases is { Phase4Start: { } writeStart, Phase4End: { } writeEnd })
        {
            yield return (writeStart, writeEnd);
        }
    }

    /// <summary>
    /// Whether a sample taken at <paramref name="at"/> lies in <paramref name="window"/> with its interval: the sample
    /// before it, at <paramref name="before"/>, too. The first sample (none before it) needs only its own time inside.
    /// </summary>
    private static bool Covers((double Start, double End) window, double at, double? before)
    {
        return at >= window.Start && at <= window.End && (before is not { } earlier || earlier >= window.Start);
    }

    /// <summary>The windows in start order, each one that overlaps the one before joined into it.</summary>
    private static IReadOnlyList<(double Start, double End)> MergeWindows(IEnumerable<(double Start, double End)> windows)
    {
        var ordered = windows.OrderBy(window => window.Start);
        return ordered.Aggregate(ImmutableList<(double Start, double End)>.Empty, JoinOrAppend);
    }

    private static ImmutableList<(double Start, double End)> JoinOrAppend(
        ImmutableList<(double Start, double End)> merged,
        (double Start, double End) window)
    {
        if (merged.IsEmpty || window.Start > merged[^1].End)
        {
            return merged.Add(window);
        }

        var last = merged[^1];
        var joined = (last.Start, Math.Max(last.End, window.End));
        return merged.SetItem(merged.Count - 1, joined);
    }
}
