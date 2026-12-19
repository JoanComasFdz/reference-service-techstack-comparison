using PerformanceTester.Reporting.Summaries;
using PerformanceTester.Reporting.Tests.Files;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class MeasuredWindowTests
{
    [Fact]
    public void Samples_ShouldKeepOnlyThoseFromTheEventTestStartToTheApiTestEnd()
    {
        // The report's window runs from 5.12345 s to 41 s.
        var report = Reports.WithSamples();
        double[] elapsed = [2, 5.12345, 6, 41, 45];
        double[] expected = [5.12345, 6, 41];

        var measured = MeasuredWindow.Samples(report, elapsed, seconds => seconds);
        Assert.Equal(expected, measured);
    }

    [Fact]
    public void Samples_WhenTheRunHasAWriteApiTest_ShouldEndWithIt()
    {
        var report = Reports.WithSamples();
        var phases = report.PhaseTimestamps with { Phase4Start = 42, Phase4End = 72 };
        var withWriteTest = report with { PhaseTimestamps = phases };
        double[] elapsed = [2, 6, 45, 72, 75];
        double[] expected = [6, 45, 72];

        var measured = MeasuredWindow.Samples(withWriteTest, elapsed, seconds => seconds);
        Assert.Equal(expected, measured);
    }

    [Fact]
    public void Samples_WhenNoneIsInsideTheWindow_ShouldKeepThemAll()
    {
        var report = Reports.WithSamples();
        double[] elapsed = [1, 2, 50];

        var measured = MeasuredWindow.Samples(report, elapsed, seconds => seconds);
        Assert.Equal(elapsed, measured);
    }
}
