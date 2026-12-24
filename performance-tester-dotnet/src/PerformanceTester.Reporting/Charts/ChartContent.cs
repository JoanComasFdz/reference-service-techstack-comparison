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
    public static string ToFileName(TestReport report)
    {
        var baseName = ReportFiles.ToBaseName(report);
        return $"{baseName}.chart.png";
    }

    /// <summary>
    /// The chart's title: "Performance Metrics - {service} - {Month dd, yyyy} at {HH:mm:ss} UTC", in English whatever the
    /// machine's culture.
    /// </summary>
    public static string FormatTitle(TestReport report)
    {
        var date = report.TestDate.ToString("MMMM dd, yyyy", CultureInfo.InvariantCulture);
        var time = report.TestDate.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        return $"Performance Metrics - {report.MonitoredProcess.Name} - {date} at {time} UTC";
    }

    /// <summary>The chart of <paramref name="report"/>.</summary>
    public static Chart Build(TestReport report)
    {
        var title = FormatTitle(report);
        var summary = StoredSummary.Read(report);
        var throughput = BuildThroughputPanel(report, summary);
        var servicePoints = report.ProcessResourceSamples.Select(sample => (sample.Timestamp, sample.CpuPercent, sample.MemoryRssMb));
        var service = BuildResourcePanel(servicePoints, summary.Service, ResourceColors.Service);
        var rabbitMqPoints = report.RabbitMqResourceSamples.Select(sample => (sample.Timestamp, sample.CpuPercent, sample.MemoryMb));
        var rabbitMq = BuildResourcePanel(rabbitMqPoints, summary.RabbitMq, ResourceColors.RabbitMq);
        var postgresPoints = report.PostgresResourceSamples.Select(sample => (sample.Timestamp, sample.CpuPercent, sample.MemoryMb));
        var postgres = BuildResourcePanel(postgresPoints, summary.Postgres, ResourceColors.Postgres);
        var systemPoints = report.SystemResourceSamples.Select(sample => (sample.Timestamp, sample.CpuPercent, sample.MemoryUsedMb));
        var system = BuildResourcePanel(systemPoints, summary.System, ResourceColors.System);
        IReadOnlyList<Panel> panels = [throughput, service, rabbitMq, postgres, system];
        var lines = PhaseMarks.Place(report);
        var labels = PhaseMarks.ListLabels(report);
        return new Chart(title, panels, lines, labels);
    }

    /// <summary>
    /// The top panel: the events consumed, the read API calls and the write API calls per second, each with the summary
    /// the report stores (<see cref="RunSummary"/>). A series without a sample is left out.
    /// </summary>
    private static Panel BuildThroughputPanel(TestReport report, RunSummary summary)
    {
        var events = BuildThroughputSeries("Consumed Events/sec", report.EventsThroughputSamples, summary.Events, ChartStyle.EventsPrimary, ChartStyle.EventsAverage);
        var api = BuildThroughputSeries("API calls/sec", report.ApiThroughputSamples, summary.Api, ChartStyle.ApiPrimary, ChartStyle.ApiAverage);
        var writeApi = BuildThroughputSeries("Write API calls/sec", report.WriteApiThroughputSamples, summary.WriteApi, ChartStyle.WriteApiPrimary, ChartStyle.WriteApiAverage);
        IReadOnlyList<Series> series = [.. events, .. api, .. writeApi];
        var left = new AxisLabel("Throughput (per second)", Colors.Black);
        return new Panel(left, NoRightAxis, series, ChartStyle.ThroughputHeight, HasTitle: true);
    }

    private static IReadOnlyList<Series> BuildThroughputSeries(
        string title,
        IReadOnlyList<ThroughputMetricSample> samples,
        ThroughputSummary summary,
        Color line,
        Color average)
    {
        if (samples.Count == 0)
        {
            return [];
        }

        var legend = Legends.DescribeThroughput(title, summary);
        var times = samples.Select(sample => sample.Timestamp.ToOADate()).ToArray();
        var rates = samples.Select(sample => sample.Rate).ToArray();
        return [new Series(legend, times, rates, summary.AvgRate, line, average, ChartStyle.PrimaryFillAlpha, YAxis.Left)];
    }

    /// <summary>
    /// A resource panel: CPU on the left axis and memory on the right, each with the summary the report stores for the
    /// measured window (<paramref name="use"/>); every sample is drawn. A series the report has no summary for is left
    /// out, so without a sample the panel keeps both axes and no series.
    /// </summary>
    private static Panel BuildResourcePanel(
        IEnumerable<(DateTime Timestamp, double Cpu, double Memory)> samples,
        ResourceUse use,
        ResourceColors colors)
    {
        var points = samples.ToList();
        var left = new AxisLabel($"{colors.Name} CPU (%)", colors.Cpu);
        var rightLabel = new AxisLabel($"{colors.Name} RAM (MiB)", colors.Ram);
        var right = new Option<AxisLabel>.Some(rightLabel);
        IReadOnlyList<Series> series = points.Count == 0 ? [] : BuildResourceSeries(points, use, colors);
        return new Panel(left, right, series, ChartStyle.Height, HasTitle: false);
    }

    private static IReadOnlyList<Series> BuildResourceSeries(
        IReadOnlyList<(DateTime Timestamp, double Cpu, double Memory)> points,
        ResourceUse use,
        ResourceColors colors)
    {
        var times = points.Select(point => point.Timestamp.ToOADate()).ToArray();
        var cpuValues = points.Select(point => point.Cpu).ToArray();
        var memoryValues = points.Select(point => point.Memory).ToArray();
        var cpu = ToResourceSeries(use.Cpu, "CPU %", times, cpuValues, colors.Cpu, colors.CpuAverage, ChartStyle.PrimaryFillAlpha, YAxis.Left);
        var memory = ToResourceSeries(use.Memory, "RAM", times, memoryValues, colors.Ram, colors.RamAverage, ChartStyle.SecondaryFillAlpha, YAxis.Right);
        return [.. cpu, .. memory];
    }

    private static IReadOnlyList<Series> ToResourceSeries(
        ResourceSummary? summary,
        string title,
        double[] times,
        double[] values,
        Color line,
        Color average,
        double fillAlpha,
        YAxis axis)
    {
        if (summary is null)
        {
            return [];
        }

        var legend = Legends.DescribeResource(title, summary);
        return [new Series(legend, times, values, summary.Avg, line, average, fillAlpha, axis)];
    }
}
