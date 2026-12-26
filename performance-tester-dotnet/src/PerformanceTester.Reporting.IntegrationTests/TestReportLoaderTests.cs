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
    public async Task LoadingAReport_ReadsBackWhatWasWritten()
    {
        // Arrange - a report already rounded as the files keep it, so nothing is lost on the way
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-test");
        var original = GoldenReports.BuildOneRun();

        try
        {
            var outputFolder = System.FileSystem.ToOutputFolder(outputDirectory);
            var writingOriginal = ReportGenerator.GenerateReportAsync(outputFolder, original);
            await Asserting.That(writingOriginal).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.ToSourceFolder(outputDirectory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();

            // Assert
            Asserting.That(report).HasEveryFieldOf(original);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadingAnEmptyFolder_ReturnsNoReports()
    {
        // Arrange
        var outputDirectory = System.FileSystem.CreateTempDirectory("loader-empty");

        try
        {
            // Act
            var sourceFolder = System.FileSystem.ToSourceFolder(outputDirectory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            // Assert
            await Asserting.That(loading).LoadsReports(0);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadingSeveralReports_LoadsEveryOne()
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
            var outputFolder = System.FileSystem.ToOutputFolder(outputDirectory);
            var writingReport1 = ReportGenerator.GenerateReportAsync(outputFolder, report1);
            await Asserting.That(writingReport1).WritesTheReportFilesTo(outputDirectory);
            var writingReport2 = ReportGenerator.GenerateReportAsync(outputFolder, report2);
            await Asserting.That(writingReport2).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.ToSourceFolder(outputDirectory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            // Assert
            await Asserting.That(loading).LoadsReports(2);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task LoadingAReport_KeepsTheThroughputRateAndCount()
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
            var outputFolder = System.FileSystem.ToOutputFolder(outputDirectory);
            var writingOriginal = ReportGenerator.GenerateReportAsync(outputFolder, original);
            await Asserting.That(writingOriginal).WritesTheReportFilesTo(outputDirectory);

            // Act
            var sourceFolder = System.FileSystem.ToSourceFolder(outputDirectory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();

            // Assert - the file keeps rates to 2 decimals
            Asserting.That(report).HasTheEventsThroughputSamples(knownSamples);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(outputDirectory);
        }
    }

    /// <summary>
    /// A report written before it was one file (as the runs in <c>results/</c>) still loads whole: the checked-in
    /// legacy files are what the tester wrote for <see cref="GoldenReports.BuildLegacyOneRun"/>.
    /// </summary>
    [Fact]
    public async Task LoadingALegacyReport_ReadsItWhole()
    {
        var directory = System.FileSystem.CreateLegacyReportDirectory("one-run");
        var original = GoldenReports.BuildLegacyOneRun();

        try
        {
            var sourceFolder = System.FileSystem.ToSourceFolder(directory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();
            Asserting.That(report).HasEveryFieldOf(original);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// The supplementary files are found by the report's file name, not by its path: a folder whose name contains
    /// <c>.json</c> doesn't change where they are looked for.
    /// </summary>
    [Fact]
    public async Task LoadingALegacyReportFromAFolderNamedWithDotJson_StillReadsItWhole()
    {
        var directory = System.FileSystem.CreateLegacyReportDirectory("one-run");
        var parent = System.FileSystem.CreateTempDirectory("loader-dot-json");
        var renamed = Path.Combine(parent, "runs.json");
        Directory.Move(directory, renamed);
        var original = GoldenReports.BuildLegacyOneRun();

        try
        {
            var sourceFolder = System.FileSystem.ToSourceFolder(renamed);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();
            Asserting.That(report).HasEveryFieldOf(original);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(parent);
        }
    }

    [Fact]
    public async Task LoadingAFolderThatIsNotThere_FailsWithFolderNotFound()
    {
        // Arrange - a path inside a fresh folder, so nothing is there
        var parent = System.FileSystem.CreateTempDirectory("loader-missing");
        var missing = Path.Combine(parent, "not-there");
        var sourceFolder = System.FileSystem.ToSourceFolder(missing);

        try
        {
            // Act
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            // Assert
            await Asserting.That(loading).FailsBecauseTheFolderIsMissing(sourceFolder);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(parent);
        }
    }

    [Fact]
    public async Task LoadingALegacyReportThatMissesASupplementaryFile_SaysSo()
    {
        var directory = System.FileSystem.CreateLegacyReportDirectory("one-run");
        var systemMetrics = Path.Combine(directory, "test-report-20261217_090507-goreferenceservice.system-metrics.json");
        File.Delete(systemMetrics);

        try
        {
            var sourceFolder = System.FileSystem.ToSourceFolder(directory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            await Asserting.That(loading).FailsToLoad("test-report-20261217_090507-goreferenceservice.system-metrics.json is missing");
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// Legacy reports from before the write test have no write API file, and the container files are optional.
    /// </summary>
    [Fact]
    public async Task LoadingALegacyReportWithoutWriteApiOrContainerFiles_HasNoneOfTheirSamples()
    {
        var directory = System.FileSystem.CreateLegacyReportDirectory("one-run");
        string[] optional = ["write-api-throughput", "rabbitmq-metrics", "postgres-metrics"];
        foreach (var suffix in optional)
        {
            var path = Path.Combine(directory, $"test-report-20261217_090507-goreferenceservice.{suffix}.json");
            File.Delete(path);
        }

        var original = GoldenReports.BuildLegacyOneRun();
        var expected = original with
        {
            WriteApiThroughputSamples = [],
            RabbitMqResourceSamples = [],
            RabbitMqContainerInfo = null,
            PostgresResourceSamples = [],
            PostgresContainerInfo = null,
        };

        try
        {
            var sourceFolder = System.FileSystem.ToSourceFolder(directory);
            var loading = TestReportLoader.LoadFromFolderAsync(sourceFolder);

            var report = await Asserting.That(loading).LoadsOneReport();
            Asserting.That(report).HasEveryFieldOf(expected);
        }
        finally
        {
            System.FileSystem.DeleteTempDirectory(directory);
        }
    }
}
