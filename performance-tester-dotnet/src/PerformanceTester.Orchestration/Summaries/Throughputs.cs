using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Summaries;

/// <summary>
/// The summaries of a report's three throughput series. Each average is the throughput the run measured and stored
/// in its results (<see cref="TestResults"/>), so the number a comparison ranks is the number in the run's report;
/// the samples only describe how the rate moved (peak, minimum, spread).
/// </summary>
internal static class Throughputs
{
    /// <summary>
    /// The consumed events: on average the events over the time from the start of publishing to the last event
    /// tracked (<see cref="ConsumeResults.ThroughputEventsPerSec"/>).
    /// </summary>
    public static ThroughputSummary Events(TestReport report)
    {
        var average = report.Results.Phase2Consume.ThroughputEventsPerSec;
        return SampleStatistics.CalculateThroughputSummary(report.EventsThroughputSamples, average);
    }

    /// <summary>
    /// The read API test's successful requests: on average its goodput from the first request to the last
    /// (<see cref="ApiResults.ThroughputCallsPerSec"/>).
    /// </summary>
    public static ThroughputSummary Api(TestReport report)
    {
        var average = report.Results.Phase3Api.ThroughputCallsPerSec;
        return SampleStatistics.CalculateThroughputSummary(report.ApiThroughputSamples, average);
    }

    /// <summary>
    /// The write API test's successful requests, as <see cref="Api"/>; an average of zero in a report from before the
    /// write test existed.
    /// </summary>
    public static ThroughputSummary WriteApi(TestReport report)
    {
        var average = report.Results.Phase4WriteApi?.ThroughputCallsPerSec ?? 0;
        return SampleStatistics.CalculateThroughputSummary(report.WriteApiThroughputSamples, average);
    }
}
