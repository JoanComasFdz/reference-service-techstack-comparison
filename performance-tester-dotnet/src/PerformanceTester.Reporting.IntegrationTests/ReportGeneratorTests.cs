using JoanComasFdz.AssertingThat;
using PerformanceTester.Reporting.IntegrationTests.Builders;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

/// <summary>
/// Integration tests for IReportGenerator (JSON report generation).
/// Tests verify report generation matches Python implementation output.
/// </summary>
public sealed class ReportGeneratorTests : IntegrationTest
{
    public ReportGeneratorTests(ITestOutputHelper output) : base(output)
    {
    }

    /// <summary>
    /// Every file, whole: each field's name, order, rounding and format. To accept a change to the format, run with
    /// <c>UPDATE_GOLDEN_FILES=1</c> and review the diff of <c>GoldenFiles/one-run/</c>.
    /// </summary>
    [Fact]
    public async Task GenerateReportAsync_ShouldWriteTheGoldenFiles()
    {
        var outputDirectory = System.FileSystem.CreateTempDirectory("golden-one-run");
        var report = GoldenReports.OneRun();

        try
        {
            await Asserting.That(System.Reporting.ReportGenerator).WritesTheGoldenFiles(outputDirectory, report, "one-run");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldCreateAllEightFiles()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithProcessName("goReferenceService")
            .WithTestDate(new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc))
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            Asserting.That(reportFiles).AreTheEightFilesOf("goreferenceservice", testReport.TestDate);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldUseCorrectDecimalPrecision()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");

        // Create test report with specific decimal precision values
        var phaseTimestamps = new PhaseTimestamps
        {
            Phase1Start = 0.0,
            Phase1End = 5.333,
            Phase2Start = 5.333,
            Phase2End = 44.556,
            Phase3Start = 45.000,
            Phase3End = 75.333
        };

        var results = new TestResults
        {
            Phase1Publish = new PublishResults
            {
                DurationSeconds = 5.333,
                ThroughputEventsPerSec = 1875.22  // 2 decimals
            },
            Phase2Consume = new ConsumeResults
            {
                DurationSeconds = 39.223,
                ThroughputEventsPerSec = 254.98
            },
            Phase3Api = new ApiResults
            {
                DurationSeconds = 30.333,
                TotalRequests = 3245,
                ThroughputCallsPerSec = 107.00,
                SuccessCount = 3245,
                SuccessPercentage = 100.0,  // 1 decimal
                ErrorCount = 0,
                ErrorPercentage = 0.0
            }
        };

        var testReport = new TestReportBuilder()
            .WithRuntime(125.456)  // 3 decimals
            .WithPhaseTimestamps(phaseTimestamps)
            .WithResults(results)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert - time in seconds: 3 decimals; throughput per second: 2; percentage: 1
            await Asserting.That(reportFiles).RecordTheRuntimeAs(125.456);
            await Asserting.That(reportFiles).RecordThePublishThroughputAs(1875.22);
            await Asserting.That(reportFiles).RecordTheApiSuccessPercentageAs(100.0);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Theory]
    [InlineData("java21SpringBootGraalReferenceService", "java21springbootgraalreferenceservice")]
    [InlineData("dotnet9AotReferenceService.exe", "dotnet9aotreferenceservice")]
    [InlineData("python ReferenceService", "python-referenceservice")]
    [InlineData("go-reference-service.dll", "go-reference-service")]
    [InlineData("rust__service--test.jar", "rust-service-test")]
    public async Task GenerateReportAsync_ShouldSanitizeProcessName(string inputName, string expectedSanitized)
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithProcessName(inputName)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            Asserting.That(reportFiles).AreAllNamedAfter(expectedSanitized);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldUseSnakeCasePropertyNames()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            await Asserting.That(reportFiles).UseSnakeCaseNames();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldFormatTimestampsCorrectly()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);
        var testReport = new TestReportBuilder()
            .WithTestDate(testDate)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            await Asserting.That(reportFiles).DateTheTestAs("2025-11-13 14:25:30");
            await Asserting.That(reportFiles).StampSamplesInIso8601();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldCalculateStatisticsCorrectly()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);
        var testReport = new TestReportBuilder()
            .WithTestDate(testDate)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithEventsThroughputSamples(ThroughputMetricSampleBuilder.CreateWithKnownStatistics(testDate))
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert - known statistics: avg=100, peak=150, min=50
            await Asserting.That(reportFiles).SummariseEventThroughputAs(avg: 100.00, min: 50.00, peak: 150.00);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldExcludeZerosFromMinCalculation()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);
        var testReport = new TestReportBuilder()
            .WithTestDate(testDate)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithEventsThroughputSamples(ThroughputMetricSampleBuilder.CreateWithZeros(testDate))
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert - values 100, 150, 0, 70, 0, 50: the min excludes zeros, the average counts their time
            const double expectedAvg = (37.0 - 10.0) / 0.5; // 27 events in the five 0.1 s windows after the first sample
            await Asserting.That(reportFiles).SummariseEventThroughputAs(avg: expectedAvg, min: 50.0);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldUseCorrectSamplingIntervals()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert - the builder's events throughput samples are 100 ms apart, its process samples 500 ms;
            // RabbitMQ's are event-driven from Docker, without an interval
            await Asserting.That(reportFiles).SampleEvery("events-throughput", 100);
            await Asserting.That(reportFiles).SampleEvery("resource-metrics", 500);
            await Asserting.That(reportFiles).HaveNoSamplingIntervalIn("rabbitmq-metrics");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_WhenSamplesAreSlowerThanAimedFor_ShouldWriteTheMeasuredInterval()
    {
        // The Windows host's system metrics aim for 500 ms but take about 2.5 s a sample: the file says what happened.
        // One gap of 3.1 s is an outlier the median ignores.
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        double[] elapsed = [8.1, 10.6, 13.1, 16.2, 18.7];
        var systemSamples = elapsed.Select(SystemSampleAt).ToList();
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithSystemResourceSamples(systemSamples)
            .Build();

        try
        {
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            await Asserting.That(reportFiles).SampleEvery("system-metrics", 2500);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_WhenASeriesHasOneSample_ShouldWriteTheIntervalAimedFor()
    {
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var apiSample = new ThroughputMetricSample { Timestamp = DateTime.UtcNow, ElapsedSeconds = 1.0, Rate = 800, CumulativeCount = 800 };
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithApiThroughputSamples([apiSample])
            .Build();

        try
        {
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            await Asserting.That(reportFiles).SampleEvery("api-throughput", 1000);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    private static SystemResourceSample SystemSampleAt(double elapsedSeconds) => new()
    {
        Timestamp = DateTime.UtcNow,
        ElapsedSeconds = elapsedSeconds,
        CpuPercent = 20,
        MemoryUsedMb = 1000,
        MemoryTotalMb = 4000,
        MemoryPercent = 25,
    };

    [Fact]
    public async Task GenerateReportAsync_ShouldDifferentiateBetweenProcessAndContainerMetrics()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            await Asserting.That(reportFiles).DescribeProcessSamplesWithRssAndThreads();
            await Asserting.That(reportFiles).DescribeContainerSamplesWithMemoryOnly();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateReportAsync_ShouldUseTwoSpaceIndentation()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("report-test");
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            // Act
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Assert
            await Asserting.That(reportFiles).IndentWithTwoSpaces();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    /// <summary>
    /// End-to-end integration test that ensures ReportGenerator and ChartGenerator work together.
    /// This test uses the production code path to catch any mismatches between what's written and what's read.
    /// Checks that the process metrics are written and read back as memory_rss_mb, not memory_mb.
    /// </summary>
    [Fact]
    public async Task ReportGenerator_And_ChartGenerator_ShouldWorkTogether_RoundTripTest()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("roundtrip-test");
        var testReport = new TestReportBuilder()
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();  // Use defaults - includes all required sample types

        try
        {
            // Act - Step 1: Generate all JSON reports using production ReportGenerator
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Act - Step 2: read the report back from its files, and draw its chart: the path a chart from old results takes
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);
            var loadedReport = await Asserting.That(loading).LoadsOneReport();
            var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, loadedReport);
            var chart = await Asserting.That(drawing).DrawsAChart();

            // Assert - the chart is a PNG of a reasonable size (not empty, not corrupted), next to the main report and
            // its 7 metric files, whose process samples have memory_rss_mb and threads
            await Asserting.That(chart).IsAValidPng();
            Asserting.That(reportFiles).HoldJsonFiles(8);
            await Asserting.That(reportFiles).DescribeProcessSamplesWithRssAndThreads();

            Output.WriteLine($"Round trip passed, chart created: {chart.Path}");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }
}
