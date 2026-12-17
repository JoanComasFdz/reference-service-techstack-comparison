using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Where the phases are on the chart's time axis: lines where consuming starts and ends and where the API test starts
/// and ends, and a label for each of the two.
/// </summary>
internal static class PhaseMarks
{
    /// <summary>The four phase lines.</summary>
    public static IReadOnlyList<PhaseLine> Lines(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        var consumeStart = Time(report, phases.Phase1Start);
        var consumeEnd = Time(report, phases.Phase2End);
        var apiStart = Time(report, phases.Phase3Start);
        var apiEnd = Time(report, phases.Phase3End);
        return
        [
            new PhaseLine(consumeStart, ChartColors.ConsumePhase),
            new PhaseLine(consumeEnd, ChartColors.ConsumeBoundary),
            new PhaseLine(apiStart, ChartColors.ApiPhase),
            new PhaseLine(apiEnd, ChartColors.ApiPhase),
        ];
    }

    /// <summary>
    /// The two phase labels: "Consume: {events}" and "API: {duration} ({workers}w)", each halfway through its phase.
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
            new PhaseLabel(consume, consumeMiddle, ChartColors.ConsumePhase),
            new PhaseLabel(api, apiMiddle, ChartColors.ApiPhase),
        ];
    }

    private static string ApiLabel(TestConfiguration configuration) =>
        string.IsNullOrEmpty(configuration.ApiDuration) ? "API"
        : configuration.ApiConcurrentWorkers > 0 ? $"API: {configuration.ApiDuration} ({configuration.ApiConcurrentWorkers}w)"
        : $"API: {configuration.ApiDuration}";

    /// <summary><paramref name="secondsSinceStart"/> on the time axis.</summary>
    private static double Time(TestReport report, double secondsSinceStart)
    {
        var at = report.TestDate.AddSeconds(secondsSinceStart);
        return at.ToOADate();
    }
}
