using JoanComasFdz.AssertingThat;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on a report <see cref="TestReportLoader"/> read back from the files <see cref="ReportGenerator"/> wrote.
/// </summary>
public static class LoadedReportAssertions
{
    /// <summary>
    /// Asserts that the test date, the service's name and the publish throughput survived the round trip.
    /// </summary>
    public static AssertingThat<TestReport> KeepsTheMainFieldsOf(
        this AssertingThat<TestReport> assertingThat,
        TestReport original)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.Equal(original.TestDate, report.TestDate);
        Assert.Equal(original.MonitoredProcess.Name, report.MonitoredProcess.Name);
        Assert.Equal(
            original.Results.Phase1Publish.ThroughputEventsPerSec,
            report.Results.Phase1Publish.ThroughputEventsPerSec);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the samples of the metric files were loaded: events and API throughput, process and system
    /// resources.
    /// </summary>
    public static AssertingThat<TestReport> HasTheSamplesOfEveryMetricFile(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.NotEmpty(report.EventsThroughputSamples);
        Assert.NotEmpty(report.ApiThroughputSamples);
        Assert.NotEmpty(report.ProcessResourceSamples);
        Assert.NotEmpty(report.SystemResourceSamples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the events throughput samples are <paramref name="expected"/>, in order: the same cumulative counts,
    /// and the same rates to the two decimals the file keeps.
    /// </summary>
    public static AssertingThat<TestReport> HasTheEventsThroughputSamples(
        this AssertingThat<TestReport> assertingThat,
        IReadOnlyList<ThroughputMetricSample> expected)
    {
        var samples = assertingThat.InstanceToAssert.EventsThroughputSamples;
        Assert.Equal(expected.Count, samples.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var expectedRate = Math.Round(expected[i].Rate, 2);
            Assert.Equal(expectedRate, samples[i].Rate, precision: 2);
            Assert.Equal(expected[i].CumulativeCount, samples[i].CumulativeCount);
        }

        return assertingThat;
    }
}
