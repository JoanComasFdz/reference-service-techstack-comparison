using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for a run: the figures its report stores (<see cref="StoredSummary"/>), computed once when
/// the test ended. Nothing is computed again from the samples, so the number a run wins a medal with is the number in
/// its file. A figure that wasn't measured is NaN.
/// </summary>
internal static class Metrics
{
    /// <summary>The figures <paramref name="report"/> stores, as the comparison ranks them.</summary>
    public static RunMetrics Measure(TestReport report)
    {
        var summary = StoredSummary.Read(report);
        var cpu = summary.Cpu;
        var margins = new RunMargins(
            summary.Events.Margin ?? double.NaN,
            summary.Api.Margin ?? double.NaN,
            summary.WriteApi.Margin ?? double.NaN,
            cpu.MsPerEventMargin ?? double.NaN,
            cpu.MsPerCallMargin ?? double.NaN,
            cpu.MsPerWriteMargin ?? double.NaN);
        var averageCpu = ReadAverage(summary.Service.Cpu);
        var peakCpu = ReadPeak(summary.Service.Cpu);
        var averageMemory = ReadAverage(summary.Service.Memory);
        var peakMemory = ReadPeak(summary.Service.Memory);
        var averageSystemCpu = ReadAverage(summary.System.Cpu);
        var peakSystemCpu = ReadPeak(summary.System.Cpu);
        var averageSystemMemory = ReadAverage(summary.System.Memory);
        return new RunMetrics(
            report,
            summary.Events,
            summary.Api,
            summary.WriteApi,
            averageCpu,
            peakCpu,
            averageMemory,
            peakMemory,
            averageSystemCpu,
            peakSystemCpu,
            averageSystemMemory,
            cpu.EventsPercent ?? double.NaN,
            cpu.ApiPercent ?? double.NaN,
            cpu.MsPerEvent ?? double.NaN,
            cpu.MsPerCall ?? double.NaN,
            cpu.WriteApiPercent ?? double.NaN,
            cpu.MsPerWrite ?? double.NaN,
            summary.Events.RampPercent ?? double.NaN,
            summary.Api.RampPercent ?? double.NaN,
            summary.WriteApi.RampPercent ?? double.NaN,
            margins);
    }

    private static double ReadAverage(ResourceSummary? resource) => resource?.Avg ?? double.NaN;

    private static double ReadPeak(ResourceSummary? resource) => resource?.Max ?? double.NaN;
}
