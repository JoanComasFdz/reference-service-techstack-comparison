using JoanComasFdz.AssertingThat;
using PerformanceTester.Reporting.IntegrationTests.Builders;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

/// <summary>
/// Integration tests for IReportGenerator (JSON report generation).
/// Tests verify the report file's name and format.
/// </summary>
public sealed class ReportGeneratorTests : IntegrationTest
{
    public ReportGeneratorTests(ITestOutputHelper output) : base(output)
    {
    }

    /// <summary>
    /// The file, whole: each field's name, order, rounding and format. To accept a change to the format, run with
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
    public async Task GenerateReportAsync_ShouldCreateTheReportFile()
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
            Asserting.That(reportFiles).IsTheFileOf("goreferenceservice", testReport.TestDate);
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
            await Asserting.That(reportFiles).DateTheTestAs("2025-11-13T14:25:30.000000");
            await Asserting.That(reportFiles).StampSamplesInIso8601();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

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
            // Act - Step 1: write the report with the production ReportGenerator
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writing = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, testReport);
            var reportFiles = await Asserting.That(writing).WritesTheReportFilesTo(outputDirectory);

            // Act - Step 2: read the report back from its file, and draw its chart: the path a chart from old results takes
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);
            var loadedReport = await Asserting.That(loading).LoadsOneReport();
            var drawing = System.Reporting.ChartGenerator.GenerateChartAsync(outputFolder, loadedReport);
            var chart = await Asserting.That(drawing).DrawsAChart();

            // Assert - the chart is a PNG of a reasonable size (not empty, not corrupted), next to the report, whose
            // process samples have memory_rss_mb and threads
            await Asserting.That(chart).IsAValidPng();
            Asserting.That(reportFiles).HoldJsonFiles(1);
            await Asserting.That(reportFiles).DescribeProcessSamplesWithRssAndThreads();

            Output.WriteLine($"Round trip passed, chart created: {chart.Path}");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }
}
