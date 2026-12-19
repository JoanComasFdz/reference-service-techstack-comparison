using JoanComasFdz.AssertingThat;
using PerformanceTester.Reporting.IntegrationTests.Builders;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

public sealed class TestReportLoaderTests : IntegrationTest
{
    public TestReportLoaderTests(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task LoadFromFolderAsync_ShouldRoundTripReportData()
    {
        // Arrange - Generate reports using production ReportGenerator
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-test");
        var testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);
        var original = new TestReportBuilder()
            .WithProcessName("goReferenceService")
            .WithTestDate(testDate)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithEventsThroughputSamples(ThroughputMetricSampleBuilder.CreateWithKnownStatistics(testDate))
            .Build();

        try
        {
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writingOriginal = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, original);
            await Asserting.That(writingOriginal).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();

            // Assert
            Asserting.That(report)
                .KeepsTheMainFieldsOf(original)
                .HasTheSamplesOfEveryMetricFile();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadFromFolderAsync_WithEmptyFolder_ShouldReturnEmptyList()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-empty");

        try
        {
            // Act
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);

            // Assert
            await Asserting.That(loading).LoadsReports(0);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadFromFolderAsync_WithMultipleReports_ShouldLoadAll()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-multi");

        var report1 = new TestReportBuilder()
            .WithProcessName("goReferenceService")
            .WithTestDate(new DateTime(2025, 11, 13, 14, 0, 0, DateTimeKind.Utc))
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        var report2 = new TestReportBuilder()
            .WithProcessName("rustReferenceService")
            .WithTestDate(new DateTime(2025, 11, 13, 15, 0, 0, DateTimeKind.Utc))
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .Build();

        try
        {
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writingReport1 = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, report1);
            await Asserting.That(writingReport1).WritesTheReportFilesTo(outputDirectory);
            var writingReport2 = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, report2);
            await Asserting.That(writingReport2).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);

            // Assert
            await Asserting.That(loading).LoadsReports(2);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadFromFolderAsync_ThroughputMapping_ShouldPreserveRateAndCount()
    {
        // Arrange - Use known samples to verify mapping
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-mapping");
        var testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);
        var knownSamples = ThroughputMetricSampleBuilder.CreateWithKnownStatistics(testDate);

        var original = new TestReportBuilder()
            .WithTestDate(testDate)
            .WithSystemInfo(SystemInfoBuilder.CreateIntelI9())
            .WithEventsThroughputSamples(knownSamples)
            .Build();

        try
        {
            var outputFolder = System.FileSystem.OutputFolder(outputDirectory);
            var writingOriginal = System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, original);
            await Asserting.That(writingOriginal).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.SourceFolder(outputDirectory);
            var loading = System.Reporting.TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();

            // Assert - the file keeps rates to 2 decimals
            Asserting.That(report).HasTheEventsThroughputSamples(knownSamples);
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }
}
