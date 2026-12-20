using JoanComasFdz.AssertingThat;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on a report <see cref="TestReportLoader"/> read back from the files <see cref="ReportGenerator"/> wrote.
/// </summary>
public static class LoadedReportAssertions
{
    /// <summary>
    /// Asserts that every field of <paramref name="original"/> survived the round trip, samples and container info
    /// included: the whole report, compared field by field, so a field the writer or the reader drops fails it.
    /// </summary>
    public static AssertingThat<TestReport> HasEveryFieldOf(
        this AssertingThat<TestReport> assertingThat,
        TestReport original)
    {
        Assert.Equivalent(original, assertingThat.InstanceToAssert, strict: true);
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
