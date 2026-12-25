using PerformanceTester.Functional;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for a run: the figures its report stores (<see cref="StoredSummary"/>), computed once when
/// the test ended. Nothing is computed again from the samples, so the number a run wins a medal with is the number in
/// its file. A figure that wasn't measured is none.
/// </summary>
internal static class Metrics
{
    /// <summary>The figures <paramref name="report"/> stores, as the comparison ranks them.</summary>
    public static RunMetrics Measure(TestReport report)
    {
        var summary = StoredSummary.Read(report);
        var cpu = summary.Cpu;
        var eventsMargin = summary.Events.Margin.ToOption();
        var apiMargin = summary.Api.Margin.ToOption();
        var writeApiMargin = summary.WriteApi.Margin.ToOption();
        var msPerEventMargin = cpu.MsPerEventMargin.ToOption();
        var msPerCallMargin = cpu.MsPerCallMargin.ToOption();
        var msPerWriteMargin = cpu.MsPerWriteMargin.ToOption();
        var margins = new RunMargins(eventsMargin, apiMargin, writeApiMargin, msPerEventMargin, msPerCallMargin, msPerWriteMargin);
        var averageCpu = ReadAverage(summary.Service.Cpu);
        var peakCpu = ReadPeak(summary.Service.Cpu);
        var averageMemory = ReadAverage(summary.Service.Memory);
        var peakMemory = ReadPeak(summary.Service.Memory);
        var averageSystemCpu = ReadAverage(summary.System.Cpu);
        var peakSystemCpu = ReadPeak(summary.System.Cpu);
        var averageSystemMemory = ReadAverage(summary.System.Memory);
        var eventsCpu = cpu.EventsPercent.ToOption();
        var apiCpu = cpu.ApiPercent.ToOption();
        var msPerEvent = cpu.MsPerEvent.ToOption();
        var msPerCall = cpu.MsPerCall.ToOption();
        var writeApiCpu = cpu.WriteApiPercent.ToOption();
        var msPerWrite = cpu.MsPerWrite.ToOption();
        var eventsRamp = summary.Events.RampPercent.ToOption();
        var apiRamp = summary.Api.RampPercent.ToOption();
        var writeApiRamp = summary.WriteApi.RampPercent.ToOption();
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
            eventsCpu,
            apiCpu,
            msPerEvent,
            msPerCall,
            writeApiCpu,
            msPerWrite,
            eventsRamp,
            apiRamp,
            writeApiRamp,
            margins);
    }

    private static Option<double> ReadAverage(ResourceSummary? resource) => (resource?.Avg).ToOption();

    private static Option<double> ReadPeak(ResourceSummary? resource) => (resource?.Max).ToOption();
}
