using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// How completely each monitor sampled the run's measured window (<see cref="MeasuredWindow"/>), computed once when the
/// test ends, from the report's samples and why a monitor stopped on its own (<see cref="MonitorStopReasons"/>). Gaps are
/// rounded to 2 decimals. The comparison decides from it whether the run is ranked.
/// </summary>
internal static class Coverage
{
    /// <summary>The coverage of the process, system and both container monitors in <paramref name="report"/>.</summary>
    public static MonitoringCoverage Calculate(TestReport report, MonitorStopReasons stops)
    {
        var serviceTimes = report.ProcessResourceSamples.Select(sample => sample.ElapsedSeconds);
        var service = Calculate(report, serviceTimes, stops.Service);
        var systemTimes = report.SystemResourceSamples.Select(sample => sample.ElapsedSeconds);
        var system = Calculate(report, systemTimes, stops.System);
        var rabbitMqTimes = report.RabbitMqResourceSamples.Select(sample => sample.ElapsedSeconds);
        var rabbitMq = Calculate(report, rabbitMqTimes, stops.RabbitMq);
        var postgresTimes = report.PostgresResourceSamples.Select(sample => sample.ElapsedSeconds);
        var postgres = Calculate(report, postgresTimes, stops.Postgres);
        return new MonitoringCoverage { Service = service, System = system, RabbitMq = rabbitMq, Postgres = postgres };
    }

    /// <summary>
    /// The coverage of one monitor's samples, taken at <paramref name="elapsedSeconds"/>: how many lie inside the
    /// measured window, and the longest stretch of it without one, the window's ends included.
    /// </summary>
    public static MonitorCoverage Calculate(TestReport report, IEnumerable<double> elapsedSeconds, Option<string> stopReason)
    {
        var start = MeasuredWindow.FindStart(report);
        var end = MeasuredWindow.FindEnd(report);
        var inside = elapsedSeconds.Where(seconds => seconds >= start && seconds <= end).Order().ToList();
        IReadOnlyList<double> points = [start, .. inside, end];
        var later = points.Skip(1);
        var largestGap = points.Zip(later, (first, second) => second - first).Max();
        var reason = stopReason.Match<string?>(some => some.Value, none => null);
        return new MonitorCoverage
        {
            Samples = inside.Count,
            LargestGapSeconds = Math.Round(largestGap, 2),
            StopReason = reason,
        };
    }
}
