using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.Summaries;
using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// What the chart of a report shows, from the report's samples: the title, the five panels with their series, legends
/// and averages, and the phases. Nothing is drawn here.
/// </summary>
internal static class ChartContent
{
    private static readonly Option<AxisLabel> NoRightAxis = new Option<AxisLabel>.None();

    /// <summary>The chart's file name, next to the report's files: <c>{base name}.chart.png</c>.</summary>
    public static string FileName(TestReport report)
    {
        var baseName = ReportFiles.BaseName(report);
        return $"{baseName}.chart.png";
    }

    /// <summary>
    /// The chart's title: "Performance Metrics - {service} - {Month dd, yyyy} at {HH:mm:ss} UTC", in English whatever the
    /// machine's culture.
    /// </summary>
    public static string Title(TestReport report)
    {
        var date = report.TestDate.ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture);
        var time = report.TestDate.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        return $"Performance Metrics - {report.MonitoredProcess.Name} - {date} at {time} UTC";
    }

    /// <summary>The chart of <paramref name="report"/>.</summary>
    public static Chart Build(TestReport report, ChartConfig config)
    {
        var title = Title(report);
        var throughput = ThroughputPanel(report, config);
        var servicePoints = report.ProcessResourceSamples.Select(sample => (sample.Timestamp, sample.ElapsedSeconds, sample.CpuPercent, sample.MemoryRssMb));
        var service = ResourcePanel(report, servicePoints, ResourceColors.Service, config);
        var rabbitMqPoints = report.RabbitMqResourceSamples.Select(sample => (sample.Timestamp, sample.ElapsedSeconds, sample.CpuPercent, sample.MemoryMb));
        var rabbitMq = ResourcePanel(report, rabbitMqPoints, ResourceColors.RabbitMq, config);
        var postgresPoints = report.PostgresResourceSamples.Select(sample => (sample.Timestamp, sample.ElapsedSeconds, sample.CpuPercent, sample.MemoryMb));
        var postgres = ResourcePanel(report, postgresPoints, ResourceColors.Postgres, config);
        var systemPoints = report.SystemResourceSamples.Select(sample => (sample.Timestamp, sample.ElapsedSeconds, sample.CpuPercent, sample.MemoryUsedMb));
        var system = ResourcePanel(report, systemPoints, ResourceColors.System, config);
        IReadOnlyList<Panel> panels = [throughput, service, rabbitMq, postgres, system];
        var lines = PhaseMarks.Lines(report);
        var labels = PhaseMarks.Labels(report);
        return new Chart(title, panels, lines, labels);
    }

    /// <summary>
    /// The top panel: the events consumed, the read API calls and the write API calls per second, each with its average. A series without a
    /// sample is left out.
    /// </summary>
    private static Panel ThroughputPanel(TestReport report, ChartConfig config)
    {
        var events = ThroughputSeries("Consumed Events/sec", report.EventsThroughputSamples, ChartColors.EventsPrimary, ChartColors.EventsAverage, config);
        var api = ThroughputSeries("API calls/sec", report.ApiThroughputSamples, ChartColors.ApiPrimary, ChartColors.ApiAverage, config);
        var writeApi = ThroughputSeries("Write API calls/sec", report.WriteApiThroughputSamples, ChartColors.WriteApiPrimary, ChartColors.WriteApiAverage, config);
        IReadOnlyList<Series> series = [.. events, .. api, .. writeApi];
        var left = new AxisLabel("Throughput (per second)", Colors.Black);
        return new Panel(left, NoRightAxis, series, config.Dimensions.ThroughputHeight, HasTitle: true);
    }

    private static IReadOnlyList<Series> ThroughputSeries(
        string title,
        IReadOnlyList<ThroughputMetricSample> samples,
        Color line,
        Color average,
        ChartConfig config)
    {
        if (samples.Count == 0)
        {
            return [];
        }

        var summary = SampleStatistics.CalculateThroughputSummary(samples, sample => sample.Rate, sample => sample.CumulativeCount);
        var legend = Legends.Throughput(title, summary);
        var times = samples.Select(sample => sample.Timestamp.ToOADate()).ToArray();
        var rates = samples.Select(sample => sample.Rate).ToArray();
        return [new Series(legend, times, rates, summary.AvgRate, line, average, config.Line.PrimaryFillAlpha, YAxis.Left)];
    }

    /// <summary>
    /// A resource panel: CPU on the left axis and memory on the right, each with its average over the measured window
    /// (<see cref="MeasuredWindow"/>); every sample is drawn. Without a sample the panel keeps both axes and no series.
    /// </summary>
    private static Panel ResourcePanel(
        TestReport report,
        IEnumerable<(DateTime Timestamp, double Elapsed, double Cpu, double Memory)> samples,
        ResourceColors colors,
        ChartConfig config)
    {
        var points = samples.ToList();
        var left = new AxisLabel($"{colors.Name} CPU (%)", colors.Cpu);
        var rightLabel = new AxisLabel($"{colors.Name} RAM (MB)", colors.Ram);
        var right = new Option<AxisLabel>.Some(rightLabel);
        IReadOnlyList<Series> series = points.Count == 0 ? [] : ResourceSeries(report, points, colors, config);
        return new Panel(left, right, series, config.Dimensions.Height, HasTitle: false);
    }

    private static IReadOnlyList<Series> ResourceSeries(
        TestReport report,
        IReadOnlyList<(DateTime Timestamp, double Elapsed, double Cpu, double Memory)> points,
        ResourceColors colors,
        ChartConfig config)
    {
        var times = points.Select(point => point.Timestamp.ToOADate()).ToArray();
        var cpuValues = points.Select(point => point.Cpu).ToArray();
        var memoryValues = points.Select(point => point.Memory).ToArray();
        var measured = MeasuredWindow.Samples(report, points, point => point.Elapsed);
        var measuredCpu = measured.Select(point => point.Cpu).ToArray();
        var measuredMemory = measured.Select(point => point.Memory).ToArray();
        var cpuSummary = SampleStatistics.CalculateResourceSummary(measuredCpu, "%");
        var memorySummary = SampleStatistics.CalculateResourceSummary(measuredMemory, "MB");
        var cpuLegend = Legends.Resource("CPU %", cpuSummary);
        var memoryLegend = Legends.Resource("RAM", memorySummary);
        return
        [
            new Series(cpuLegend, times, cpuValues, cpuSummary.Avg, colors.Cpu, colors.CpuAverage, config.Line.PrimaryFillAlpha, YAxis.Left),
            new Series(memoryLegend, times, memoryValues, memorySummary.Avg, colors.Ram, colors.RamAverage, config.Line.SecondaryFillAlpha, YAxis.Right),
        ];
    }
}
