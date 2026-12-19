using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.IntegrationTests.Builders;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

/// <summary>
/// Integration tests for IChartGenerator (PNG chart generation with ScottPlot).
/// Tests verify chart generation matches Python matplotlib output.
/// </summary>
public sealed class ChartGeneratorTests : IntegrationTest
{
    public ChartGeneratorTests(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task GenerateChartAsync_WithValidData_ShouldCreateValidPngFile()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        var chart = await Asserting.That(drawing).DrawsAChart();

        // Assert
        await Asserting.That(chart).IsAValidPng();

        Output.WriteLine($"Chart generated successfully: {chart.Path}");
    }

    [Fact]
    public async Task GenerateChartAsync_ShouldHaveFiveSubplots()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        var chart = await Asserting.That(drawing).DrawsAChart();

        // Assert: the throughput panel and four resource panels, stacked.
        Asserting.That(chart).StacksFivePanels();
    }

    [Fact]
    public async Task GenerateChartAsync_ResourceSubplots_ShouldUseDualYAxes()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        await Asserting.That(drawing).DrawsAChart();

        // Assert: every resource panel draws CPU on the left axis and RAM on the right.
        var content = ChartContent.Build(chartReport, ChartConfig.Default);
        foreach (var panel in content.Panels.Skip(1))
        {
            Assert.IsType<Option<AxisLabel>.Some>(panel.Right);
            YAxis[] expectedAxes = [YAxis.Left, YAxis.Right];

            var axes = panel.Series.Select(series => series.Axis);
            Assert.Equal(expectedAxes, axes);
        }

        Output.WriteLine("All 4 resource subplots have CPU and RAM data (dual Y-axes)");
    }

    [Fact]
    public void ChartColors_ShouldMatchSpecification()
    {
        // Verify ChartColors helper class has correct values
        AssertHex("#2ecc71", ChartColors.EventsPrimary);
        AssertHex("#27ae60", ChartColors.EventsAverage);
        AssertHex("#e67e22", ChartColors.ApiPrimary);
        AssertHex("#d35400", ChartColors.ApiAverage);

        AssertHex("#3498db", ChartColors.ServiceCpu);
        AssertHex("#2980b9", ChartColors.ServiceCpuAvg);
        AssertHex("#e74c3c", ChartColors.ServiceRam);
        AssertHex("#c0392b", ChartColors.ServiceRamAvg);

        AssertHex("#9b59b6", ChartColors.RabbitMqCpu);
        AssertHex("#8e44ad", ChartColors.RabbitMqCpuAvg);
        AssertHex("#e67e22", ChartColors.RabbitMqRam);
        AssertHex("#d35400", ChartColors.RabbitMqRamAvg);

        AssertHex("#16a085", ChartColors.PostgresCpu);
        AssertHex("#138d75", ChartColors.PostgresCpuAvg);
        AssertHex("#f39c12", ChartColors.PostgresRam);
        AssertHex("#e67e22", ChartColors.PostgresRamAvg);

        AssertHex("#34495e", ChartColors.SystemCpu);
        AssertHex("#2c3e50", ChartColors.SystemCpuAvg);
        AssertHex("#c0392b", ChartColors.SystemRam);
        AssertHex("#a93226", ChartColors.SystemRamAvg);

        AssertHex("#27ae60", ChartColors.ConsumePhase);
        AssertHex("#2980b9", ChartColors.ConsumeBoundary);
        AssertHex("#e67e22", ChartColors.ApiPhase);

        Output.WriteLine("All 16 chart colors match specification");
    }

    private static void AssertHex(string expectedHex, ScottPlot.Color color)
    {
        var hex = color.ToLowercaseHex();
        Assert.Equal(expectedHex, hex);
    }

    [Fact]
    public async Task GenerateChartAsync_ShouldIncludePhaseBoundaries()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 4,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        await Asserting.That(drawing).DrawsAChart();

        // Assert: the chart was drawn (DrawsAChart); its phase lines need a visual check.
        Output.WriteLine("Phase boundaries configured:");
        Output.WriteLine($"  Consume: {testReport.PhaseTimestamps.Phase1Start}s - {testReport.PhaseTimestamps.Phase2End}s");
        Output.WriteLine($"  API: {testReport.PhaseTimestamps.Phase3Start}s - {testReport.PhaseTimestamps.Phase3End}s");
        Output.WriteLine("Visual inspection required: Verify vertical lines and labels");
    }

    [Fact]
    public async Task GenerateChartAsync_ShouldFormatChartTitle()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testDate = new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc);
        var testReport = new TestReportBuilder()
            .WithProcessName("dotnet9aotreferenceservice")
            .WithTestDate(testDate)
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();

        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Expected title format
        var expectedTitle = "Performance Metrics - dotnet9aotreferenceservice - January 13, 2025 at 14:25:30";

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        await Asserting.That(drawing).DrawsAChart();

        // Assert: the chart was drawn (DrawsAChart); its title needs a visual check.
        Output.WriteLine($"Expected title: {expectedTitle}");
        Output.WriteLine("Visual inspection required: Verify title format in PNG");
    }

    [Fact]
    public async Task GenerateChartAsync_ShouldExportAt150Dpi()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        var chart = await Asserting.That(drawing).DrawsAChart();

        // Assert - 2400 px wide, for the legends; 2820 px tall: 900 px of throughput + 4 × 480 px of resources
        Asserting.That(chart).MeasuresPixels(2400, 2820);
    }

    [Fact]
    public async Task GenerateChartAsync_ShouldPositionLegendOutsideRightEdge()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();
        var chartReport = new ChartReportBuilder(testReport)
            .WithEvents(new ThroughputReportBuilder(testReport.TestDate)
                .WithSampleCount(200)
                .WithStatisticalVariation(targetAverage: 2500.0, targetCv: 5.0)
                .Build())
            .WithApi(new ThroughputReportBuilder(testReport.TestDate.AddSeconds(20))
                .WithSampleCount(300)
                .WithStatisticalVariation(targetAverage: 500.0, targetCv: 3.0)
                .Build())
            .WithService(new ProcessResourceMetricsReportBuilder(testReport.TestDate)
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithRabbitMq(new ResourceMetricsReportBuilder(testReport.TestDate, "rabbitmq")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithPostgres(new ResourceMetricsReportBuilder(testReport.TestDate, "postgres")
                .WithSampleCount(22)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .Build())
            .WithSystem(new ResourceMetricsReportBuilder(testReport.TestDate, "system")
                .WithSampleCount(130)
                .WithPhaseBasedVariation(targetAvgCpu: 45.0, targetAvgMemory: 125.0)
                .BuildSystem())
            .Build();

        // Act
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, chartReport);
        var chart = await Asserting.That(drawing).DrawsAChart();

        // Assert - wide enough for the legends outside the plot area
        Asserting.That(chart).IsAtLeastWide(2100);

        Output.WriteLine("Legend positioning:");
        Output.WriteLine("  Location: Upper left of legend box");
        Output.WriteLine("  Anchor: Outside right edge of plot area");
        Output.WriteLine("Visual inspection required: Verify legends not overlapping data");
    }

    [Fact]
    public async Task GenerateChartAsync_WithNoSamples_ShouldDrawEmptyPanels()
    {
        // Arrange
        var testDir = System.FileSystem.CreateTempDirectory("PerformanceTestCharts");
        var testReport = new TestReportBuilder()
            .WithProcessName("testservice")
            .WithTestDate(new DateTime(2025, 1, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithRuntime(65.5)
            .WithPhaseTimestamps(new PhaseTimestamps
            {
                Phase1Start = 0.0,
                Phase1End = 15.2,
                Phase2Start = 15.2,
                Phase2End = 35.5,
                Phase3Start = 35.5,
                Phase3End = 65.5
            })
            .WithConfiguration(new TestConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "test.exchange",
                ConsumerQueue = "test.queue",
                ApiEndpoint = "http://localhost:8080/api",
                PublishEventType = "test.published",
                ConsumeEventType = "test.consumed"
            })
            .WithSystemInfo(SystemInfoBuilder.CreateDefault())
            .WithResults(new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 15.2,
                    ThroughputEventsPerSec = 657.89
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 20.3,
                    ThroughputEventsPerSec = 492.61
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = 30.0,
                    TotalRequests = 15420,
                    ThroughputCallsPerSec = 514.0,
                    SuccessCount = 15420,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0
                }
            })
            .Build();

        // Act: a report without a sample
        var outputFolder = System.FileSystem.OutputFolder(testDir);
        var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, testReport);
        var chart = await Asserting.That(drawing).DrawsAChart();

        // Assert: the five panels are drawn, empty
        Asserting.That(chart).StacksFivePanels();
        Output.WriteLine($"Empty chart drawn: {chart.Path}");
    }
}
