namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "Performance Highlights": the best run on six measures, and on the write API's throughput when a
/// run has a write test. A tie goes to the run that comes first.
/// </summary>
internal static class Highlights
{
    /// <summary>The section's lines.</summary>
    /// <param name="runs">The runs compared, one per report in <see cref="ValueObjects.ReportsToCompare"/>, so at least one.</param>
    public static IReadOnlyList<string> Lines(IReadOnlyList<RunMetrics> runs)
    {
        var fastestEvents = Highest(runs, run => run.Events.AvgRate);
        var fastestApi = Highest(runs, run => run.Api.AvgRate);
        var stablestEvents = Lowest(runs, run => run.Events.CvRate);
        var stablestApi = Lowest(runs, run => run.Api.CvRate);
        var lowestCpu = Lowest(runs, run => run.AverageCpu);
        var lowestMemory = Lowest(runs, run => run.PeakMemory);
        var eventsRate = Formatting.Number(fastestEvents.Events.AvgRate, 2);
        var apiRate = Formatting.Number(fastestApi.Api.AvgRate, 2);
        var eventsCv = Formatting.Number(stablestEvents.Events.CvRate, 1);
        var apiCv = Formatting.Number(stablestApi.Api.CvRate, 1);
        var cpu = Formatting.Number(lowestCpu.AverageCpu, 2);
        var memory = Formatting.Number(lowestMemory.PeakMemory, 2);
        var writeApi = FastestWriteApi(runs);
        return
        [
            "## Performance Highlights",
            string.Empty,
            $"- **Fastest Event Processing:** {fastestEvents.Report.MonitoredProcess.Name} - {eventsRate} events/s",
            $"- **Fastest API Throughput:** {fastestApi.Report.MonitoredProcess.Name} - {apiRate} calls/s",
            .. writeApi,
            $"- **Most Stable Event Processing:** {stablestEvents.Report.MonitoredProcess.Name} - CV: {eventsCv}%",
            $"- **Most Stable API Throughput:** {stablestApi.Report.MonitoredProcess.Name} - CV: {apiCv}%",
            $"- **Lowest Average CPU Usage:** {lowestCpu.Report.MonitoredProcess.Name} - {cpu}%",
            $"- **Lowest Peak Memory Usage:** {lowestMemory.Report.MonitoredProcess.Name} - {memory} MB",
            string.Empty,
        ];
    }

    private static IReadOnlyList<string> FastestWriteApi(IReadOnlyList<RunMetrics> runs)
    {
        var written = runs.Where(run => run.Report.Results.Phase4WriteApi is not null).ToList();
        if (written.Count == 0)
        {
            return [];
        }

        var fastest = Highest(written, run => run.WriteApi.AvgRate);
        var rate = Formatting.Number(fastest.WriteApi.AvgRate, 2);
        return [$"- **Fastest Write API Throughput:** {fastest.Report.MonitoredProcess.Name} - {rate} calls/s"];
    }

    private static RunMetrics Highest(IReadOnlyList<RunMetrics> runs, Func<RunMetrics, double> measure) =>
        runs.OrderByDescending(measure).First();

    private static RunMetrics Lowest(IReadOnlyList<RunMetrics> runs, Func<RunMetrics, double> measure) =>
        runs.OrderBy(measure).First();
}
