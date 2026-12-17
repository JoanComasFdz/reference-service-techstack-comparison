using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.Tests.Files;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class ChartContentTests
{
    private static readonly ChartConfig Config = ChartConfig.Default;

    [Fact]
    public void FileName_ShouldSitNextToTheReportsFiles()
    {
        var report = Reports.WithSamples();

        var fileName = ChartContent.FileName(report);
        Assert.Equal("test-report-20261217_090507-go-referenceservice.chart.png", fileName);
    }

    [Fact]
    public void Title_ShouldBeInEnglishWhateverTheCulture()
    {
        var report = Reports.WithSamples();
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var title = ChartContent.Title(report);
            Assert.Equal("Performance Metrics - go ReferenceService.exe - December 17, 2026 at 09:05:07", title);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Build_ShouldStackFivePanelsWithTheirAxes()
    {
        var report = Reports.WithSamples();
        string[] expectedLeft = ["Throughput (per second)", "Service CPU (%)", "RabbitMQ CPU (%)", "PostgreSQL CPU (%)", "Overall System CPU (%)"];

        var chart = ChartContent.Build(report, Config);
        Assert.Equal(expectedLeft, chart.Panels.Select(panel => panel.Left.Text));
        Assert.IsType<Option<AxisLabel>.None>(chart.Panels[0].Right);
        var serviceRight = Assert.IsType<Option<AxisLabel>.Some>(chart.Panels[1].Right);
        Assert.Equal("Service RAM (MB)", serviceRight.Value.Text);
        Assert.Equal([Config.Dimensions.ThroughputHeight, Config.Dimensions.Height], chart.Panels.Take(2).Select(panel => panel.Height));
        Assert.True(chart.Panels[0].HasTitle);
    }

    [Fact]
    public void Build_ShouldDrawEachSeriesWithItsAverageAndLegend()
    {
        var report = Reports.WithSamples();

        var chart = ChartContent.Build(report, Config);
        var events = chart.Panels[0].Series[0];
        var cpu = chart.Panels[1].Series[0];
        var memory = chart.Panels[1].Series[1];
        Assert.Equal(25.06, events.Average);
        Assert.StartsWith("Consumed Events/sec\nAvg: 25.1 (39.90", events.Legend);
        Assert.Equal([0, 50.126], events.Values);
        Assert.Equal(16.17, cpu.Average);
        Assert.Equal(YAxis.Left, cpu.Axis);
        Assert.StartsWith("RAM\nAvg: 40.6 MB", memory.Legend);
        Assert.Equal(YAxis.Right, memory.Axis);
    }

    [Fact]
    public void Build_WhenASeriesHasNoSample_ShouldLeaveItOutButKeepThePanel()
    {
        var report = Reports.WithSamples() with { ApiThroughputSamples = [], RabbitMqResourceSamples = [] };

        var chart = ChartContent.Build(report, Config);
        Assert.Single(chart.Panels[0].Series);
        Assert.Empty(chart.Panels[2].Series);
        Assert.IsType<Option<AxisLabel>.Some>(chart.Panels[2].Right);
    }

    [Fact]
    public void Build_ShouldMarkThePhases()
    {
        var report = Reports.WithSamples();
        var consumeStart = Reports.TestDate.AddSeconds(5.12345).ToOADate();
        var apiEnd = Reports.TestDate.AddSeconds(41).ToOADate();
        var apiMiddle = Reports.TestDate.AddSeconds(26).ToOADate();

        var chart = ChartContent.Build(report, Config);
        Assert.Equal(4, chart.PhaseLines.Count);
        Assert.Equal(consumeStart, chart.PhaseLines[0].Time, 9);
        Assert.Equal(apiEnd, chart.PhaseLines[3].Time, 9);
        Assert.Equal(["Consume: 100", "API: 30s (1w)"], chart.PhaseLabels.Select(label => label.Text));
        Assert.Equal(apiMiddle, chart.PhaseLabels[1].Time, 9);
    }
}
