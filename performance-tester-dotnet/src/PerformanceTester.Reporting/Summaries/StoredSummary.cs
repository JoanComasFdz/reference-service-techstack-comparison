namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// The figures a report stores (<see cref="TestReport.Summary"/>). A report written before they were stored has only
/// its throughputs' averages (<see cref="TestResults"/>): everything else in its summary is not measured.
/// </summary>
internal static class StoredSummary
{
    private static readonly ResourceUse NotMeasured = new();

    /// <summary>The summary <paramref name="report"/> stores; or, for an older report, one with only its averages.</summary>
    public static RunSummary Of(TestReport report) => report.Summary ?? AveragesOnly(report);

    private static RunSummary AveragesOnly(TestReport report)
    {
        var events = AverageOnly(report.Results.Phase2Consume.ThroughputEventsPerSec);
        var api = AverageOnly(report.Results.Phase3Api.ThroughputCallsPerSec);
        var writeAverage = report.Results.Phase4WriteApi?.ThroughputCallsPerSec ?? 0;
        var writeApi = AverageOnly(writeAverage);
        return new RunSummary
        {
            Events = events,
            Api = api,
            WriteApi = writeApi,
            SuccessfulRequestsMargin = 0,
            WriteApiSuccessfulRequestsMargin = 0,
            Cpu = new CpuPerWork(),
            Service = NotMeasured,
            System = NotMeasured,
            RabbitMq = NotMeasured,
            Postgres = NotMeasured,
        };
    }

    private static ThroughputSummary AverageOnly(double average) => new()
    {
        AvgRate = average,
        PeakRate = 0,
        MinRate = 0,
        StdDevRate = 0,
        CvRate = 0,
        AvgResponseTimeMs = average > 0 ? 1000 / average : 0,
        TotalSamples = 0,
        TotalCount = 0,
    };
}
