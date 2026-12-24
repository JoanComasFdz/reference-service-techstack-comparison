using PerformanceTester.Functional;
using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.Tests.Files;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class ChartContentTests
{
    public sealed class ToFileName
    {
        [Fact]
        public void AnyReport_SitsNextToTheReportFiles()
        {
            var report = Reports.WithSamples();

            var fileName = ChartContent.ToFileName(report);
            Assert.Equal("test-report-20261217_090507-go-referenceservice.chart.png", fileName);
        }
    }

    public sealed class FormatTitle
    {
        [Fact]
        public void AnyCulture_IsInEnglish()
        {
            var report = Reports.WithSamples();

            var title = Cultures.Under(Cultures.German, () => ChartContent.FormatTitle(report));
            Assert.Equal("Performance Metrics - go ReferenceService.exe - December 17, 2026 at 09:05:07 UTC", title);
        }
    }

    public sealed class Build
    {
        [Fact]
        public void AnyReport_StacksFivePanelsWithTheirAxes()
        {
            var report = Reports.WithSamples();
            string[] expectedLeft = ["Throughput (per second)", "Service CPU (%)", "RabbitMQ CPU (%)", "PostgreSQL CPU (%)", "Overall System CPU (%)"];
            int[] expectedHeights = [ChartStyle.ThroughputHeight, ChartStyle.Height];

            var chart = ChartContent.Build(report);
            var leftLabels = chart.Panels.Select(panel => panel.Left.Text);
            Assert.Equal(expectedLeft, leftLabels);
            Assert.IsType<Option<AxisLabel>.None>(chart.Panels[0].Right);
            var serviceRight = Assert.IsType<Option<AxisLabel>.Some>(chart.Panels[1].Right);
            Assert.Equal("Service RAM (MiB)", serviceRight.Value.Text);
            Assert.Equal(expectedHeights, chart.Panels.Take(2).Select(panel => panel.Height));
            Assert.True(chart.Panels[0].HasTitle);
        }

        [Fact]
        public void AnyReport_DrawsEachSeriesWithItsAverageAndLegend()
        {
            var report = Reports.WithSamples();
            double[] expectedEventValues = [0, 50.126];

            var chart = ChartContent.Build(report);
            var events = chart.Panels[0].Series[0];
            var cpu = chart.Panels[1].Series[0];
            var memory = chart.Panels[1].Series[1];
            Assert.Equal(50, events.Average);
            Assert.StartsWith("Consumed Events/sec\nAvg: 50.0 (20.00", events.Legend);
            Assert.Equal(expectedEventValues, events.Values);
            Assert.Equal(16.17, cpu.Average);
            Assert.Equal(YAxis.Left, cpu.Axis);
            Assert.StartsWith("RAM\nAvg: 40.6 MiB", memory.Legend);
            Assert.Equal(YAxis.Right, memory.Axis);
        }

        [Fact]
        public void ResourcePanels_DrawCpuOnTheLeftAndRamOnTheRight()
        {
            var report = Reports.BuildRounded();
            YAxis[] expectedAxes = [YAxis.Left, YAxis.Right];

            var chart = ChartContent.Build(report);
            var resourcePanels = chart.Panels.Skip(1).ToList();
            Assert.Equal(4, resourcePanels.Count);
            Assert.All(resourcePanels, panel =>
            {
                Assert.IsType<Option<AxisLabel>.Some>(panel.Right);
                var axes = panel.Series.Select(series => series.Axis);
                Assert.Equal(expectedAxes, axes);
            });
        }

        [Fact]
        public void ASeriesHasNoSample_LeavesItOutButKeepsThePanel()
        {
            var report = Reports.WithSamples() with { ApiThroughputSamples = [], RabbitMqResourceSamples = [] };

            var chart = ChartContent.Build(report);
            Assert.Single(chart.Panels[0].Series);
            Assert.Empty(chart.Panels[2].Series);
            Assert.IsType<Option<AxisLabel>.Some>(chart.Panels[2].Right);
        }

        [Fact]
        public void AnyReport_MarksThePhases()
        {
            var report = Reports.WithSamples();
            var consumeStart = Reports.TestDate.AddSeconds(5.12345).ToOADate();
            var apiEnd = Reports.TestDate.AddSeconds(41).ToOADate();
            var apiMiddle = Reports.TestDate.AddSeconds(26).ToOADate();
            string[] expectedLabels = ["Consume: 100", "API: 30s (1w)"];

            var chart = ChartContent.Build(report);
            Assert.Equal(4, chart.PhaseLines.Count);
            Assert.Equal(consumeStart, chart.PhaseLines[0].Time, 9);
            Assert.Equal(apiEnd, chart.PhaseLines[3].Time, 9);
            var labels = chart.PhaseLabels.Select(label => label.Text);
            Assert.Equal(expectedLabels, labels);
            Assert.Equal(apiMiddle, chart.PhaseLabels[1].Time, 9);
        }
    }
}
