using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Where the phases are on the chart's time axis: lines where consuming starts and ends, where the API test starts and
/// ends and, in a report that has one, where the write API test starts and ends; and a label for each phase.
/// </summary>
internal static class PhaseMarks
{
    /// <summary>The phase lines: four, and two more for the write API test when the report has one.</summary>
    public static IReadOnlyList<PhaseLine> Place(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        var consumeStart = Time(report, phases.Phase1Start);
        var consumeEnd = Time(report, phases.Phase2End);
        var apiStart = Time(report, phases.Phase3Start);
        var apiEnd = Time(report, phases.Phase3End);
        return
        [
            new PhaseLine(consumeStart, ChartStyle.ConsumePhase),
            new PhaseLine(consumeEnd, ChartStyle.ConsumeBoundary),
            new PhaseLine(apiStart, ChartStyle.ApiPhase),
            new PhaseLine(apiEnd, ChartStyle.ApiPhase),
            .. WriteApiLines(report),
        ];
    }

    private static IReadOnlyList<PhaseLine> WriteApiLines(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        if (phases.Phase4Start is not { } start || phases.Phase4End is not { } end)
        {
            return [];
        }

        var writeStart = Time(report, start);
        var writeEnd = Time(report, end);
        return
        [
            new PhaseLine(writeStart, ChartStyle.WriteApiPhase),
            new PhaseLine(writeEnd, ChartStyle.WriteApiPhase),
        ];
    }

    /// <summary>
    /// The phase labels: "Consume: {events}", "API: {duration} ({workers}w)" and, when the report has a write API test,
    /// "Write API", each halfway through its phase.
    /// </summary>
    public static IReadOnlyList<PhaseLabel> Labels(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        var configuration = report.Configuration;
        var consumeMiddle = Time(report, (phases.Phase1Start + phases.Phase2End) / 2);
        var apiMiddle = Time(report, (phases.Phase3Start + phases.Phase3End) / 2);
        var consume = configuration.NumEvents > 0 ? $"Consume: {configuration.NumEvents}" : "Consume";
        var api = ApiLabel(configuration);
        return
        [
            new PhaseLabel(consume, consumeMiddle, ChartStyle.ConsumePhase),
            new PhaseLabel(api, apiMiddle, ChartStyle.ApiPhase),
            .. WriteApiLabel(report),
        ];
    }

    private static IReadOnlyList<PhaseLabel> WriteApiLabel(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        if (phases.Phase4Start is not { } start || phases.Phase4End is not { } end)
        {
            return [];
        }

        var middle = Time(report, (start + end) / 2);
        return [new PhaseLabel("Write API", middle, ChartStyle.WriteApiPhase)];
    }

    private static string ApiLabel(ReportConfiguration configuration)
    {
        return string.IsNullOrEmpty(configuration.ApiDuration) ? "API"
        : configuration.ApiConcurrentWorkers > 0 ? $"API: {configuration.ApiDuration} ({configuration.ApiConcurrentWorkers}w)"
        : $"API: {configuration.ApiDuration}";
    }

    /// <summary><paramref name="secondsSinceStart"/> on the time axis.</summary>
    private static double Time(TestReport report, double secondsSinceStart)
    {
        var at = report.TestDate.AddSeconds(secondsSinceStart);
        return at.ToOADate();
    }
}
