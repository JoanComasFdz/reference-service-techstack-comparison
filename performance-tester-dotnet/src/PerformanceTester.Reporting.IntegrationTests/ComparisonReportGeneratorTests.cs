using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.IntegrationTests.Builders;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

/// <summary>
/// Integration tests for ComparisonReportGenerator (Markdown comparison reports).
/// Tests verify comparison report generation with rankings and statistics.
/// </summary>
public sealed class ComparisonReportGeneratorTests : IntegrationTest
{
    /// <summary>
    /// Phases over the builder's process samples (0 s to 4.5 s): the event test until 2.5 s, then the API test, so each
    /// phase's CPU, and the CPU time per event and per call, is measured.
    /// </summary>
    private static readonly PhaseTimestamps OverTheSamples = new()
    {
        Phase1Start = 0,
        Phase1End = 2.5,
        Phase2Start = 0,
        Phase2End = 2.5,
        Phase3Start = 2.5,
        Phase3End = 4.5,
    };

    public ComparisonReportGeneratorTests(ITestOutputHelper output) : base(output)
    {
    }

    /// <summary>
    /// The whole comparison, apart from when and on which .NET it was made. To accept a change to the format, run with
    /// <c>UPDATE_GOLDEN_FILES=1</c> and review the diff of <c>GoldenFiles/three-runs/</c>.
    /// </summary>
    [Fact]
    public async Task GenerateComparisonReportAsync_ShouldWriteTheGoldenComparison()
    {
        var outputDirectory = System.FileSystem.CreateTempDirectory("golden-three-runs");
        var reports = GoldenReports.ThreeRuns().ToCompare();

        try
        {
            await Asserting.That(System.Reporting.ComparisonReportGenerator).WritesTheGoldenComparison(outputDirectory, reports, "three-runs");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(outputDirectory);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_WithTwoReports_CreatesValidMarkdown()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("goReferenceService")
                .WithRuntime(100.5)
                .WithCpu(25.5)
                .WithMemory(150.0)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("rustReferenceService")
                .WithRuntime(95.2)
                .WithCpu(22.3)
                .WithMemory(120.0)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert
            Asserting.That(comparison)
                .HasEverySection()
                .Lists("goReferenceService", "rustReferenceService")
                .ExplainsTheThroughputStatistics();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_WithThreeReports_AwardsCorrectMedals()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            // rustReferenceService: Best runtime (lowest), worst CPU (highest)
            new TestReportBuilder()
                .WithProcessName("rustReferenceService")
                .WithRuntime(90.0)
                .WithCpu(30.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(100.0)
                .WithEventsThroughput(1000.0)
                .Build(),

            // goReferenceService: Medium runtime, best CPU (lowest), worst memory (highest)
            new TestReportBuilder()
                .WithProcessName("goReferenceService")
                .WithRuntime(95.0)
                .WithCpu(20.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(200.0)
                .WithEventsThroughput(1500.0)
                .Build(),

            // dotnet9ReferenceService: Worst runtime (highest), medium CPU, best memory (lowest), best throughput (highest)
            new TestReportBuilder()
                .WithProcessName("dotnet9ReferenceService")
                .WithRuntime(100.0)
                .WithCpu(25.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(80.0)
                .WithEventsThroughput(2000.0)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert - runtime is not ranked; resources: lower is better; throughput: higher is better
            Asserting.That(comparison)
                .AwardsTimes("## Test Runs Overview", "🥇", 0) // runtime is not ranked
                .AwardsTo("### Event Processing Throughput", "dotnet9ReferenceService", "2000.00 ±2.3% 🥇")
                .AwardsTo("### Event Processing Throughput", "goReferenceService", "1500.00 ±2.0% 🥈")
                .AwardsTo("### Event Processing Throughput", "rustReferenceService", "1000.00 ±2.1% 🥉")
                .AwardsTo("### Process CPU Usage", "goReferenceService", "0.050 ±9.2% 🥇")
                .AwardsTo("### Process CPU Usage", "dotnet9ReferenceService", "0.062 ±7.5% 🥈")
                .AwardsTo("### Process CPU Usage", "rustReferenceService", "0.075 ±6.3% 🥉")
                .AwardsTo("### Process Memory Usage", "dotnet9ReferenceService", "80.00 ±3.0% 🥇")
                .AwardsTo("### Process Memory Usage", "rustReferenceService", "100.00 ±3.0% 🥈")
                .AwardsTo("### Process Memory Usage", "goReferenceService", "200.00 ±3.0% 🥉");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Theory]
    [InlineData(2)] // an event test of two 500 ms windows: too few samples
    [InlineData(30)] // a run still ramping up: its samples move together and count as fewer than two
    public async Task GenerateComparisonReport_WhenAnEventMarginCantBeEstimated_ShouldShowItAsUnknownAndShareTheMedal(int windows)
    {
        // Arrange: the faster run's events per second rise from 1,600 to 2,400 over its windows (2,000 on average);
        // the slower one's vary around 1,000. Without a margin for the faster one, the gap can't be told from noise.
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var testDate = new DateTime(2025, 1, 13, 14, 25, 30);
        var rising = Enumerable.Range(0, windows)
            .Select(index => new ThroughputMetricSample
            {
                Timestamp = testDate.AddSeconds(index * 0.5),
                ElapsedSeconds = index * 0.5,
                Rate = 1600 + (800.0 * index / (windows - 1)),
                CumulativeCount = (index + 1) * 1000,
            })
            .ToList();
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("rampingService")
                .WithTestDate(testDate)
                .WithEventsThroughput(2000.0)
                .WithEventsThroughputSamples(rising)
                .Build(),
            new TestReportBuilder()
                .WithProcessName("steadyService")
                .WithTestDate(testDate)
                .WithEventsThroughput(1000.0)
                .Build(),
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert
            Asserting.That(comparison)
                .AwardsTo("### Event Processing Throughput", "rampingService", "2000.00 ±? 🥇")
                .AwardsTo("### Event Processing Throughput", "steadyService", "1000.00 ±2.1% 🥇");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_WithIdenticalValues_AwardsOnlyOneMedal()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");

        // All three services have identical memory (should all get 🥇, no 🥈 or 🥉)
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("service1")
                .WithRuntime(100.0)
                .WithCpu(25.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(80.0)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("service2")
                .WithRuntime(100.0)
                .WithCpu(30.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(80.0)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("service3")
                .WithRuntime(100.0)
                .WithCpu(35.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(80.0)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert - the identical memory all gets gold (Avg and Peak); the CPU time per event of the CPU usages (25, 30, 35) gets distinct medals
            Asserting.That(comparison)
                .AwardsTimes("### Process Memory Usage", "🥇", 6)
                .AwardsTimes("### Process Memory Usage", "🥈", 0)
                .AwardsTimes("### Process Memory Usage", "🥉", 0)
                .Awards("### Process CPU Usage", "0.062 ±7.5% 🥇", "0.075 ±6.3% 🥈", "0.087 ±5.4% 🥉");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_SortsByHigherIsBetter_ThroughputDescending()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("slowService")
                .WithEventsThroughput(500.0)
                .WithApiThroughput(50.0)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("fastService")
                .WithEventsThroughput(2000.0)
                .WithApiThroughput(200.0)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("mediumService")
                .WithEventsThroughput(1000.0)
                .WithApiThroughput(100.0)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert - throughput is sorted highest first
            Asserting.That(comparison)
                .RanksInOrder("### Event Processing Throughput", "fastService", "mediumService", "slowService")
                .RanksInOrder("### API Throughput", "fastService", "mediumService", "slowService");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_SortsByLowerIsBetter_MemoryAscending()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("highMemoryService")
                .WithMemory(500.0)
                .WithCpu(50.0)
                .WithPhaseTimestamps(OverTheSamples)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("lowMemoryService")
                .WithMemory(100.0)
                .WithCpu(10.0)
                .WithPhaseTimestamps(OverTheSamples)
                .Build(),

            new TestReportBuilder()
                .WithProcessName("mediumMemoryService")
                .WithMemory(250.0)
                .WithCpu(25.0)
                .WithPhaseTimestamps(OverTheSamples)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert - resource usage is sorted lowest first
            Asserting.That(comparison)
                .RanksInOrder("### Process Memory Usage", "lowMemoryService", "mediumMemoryService", "highMemoryService")
                .RanksInOrder("### Process CPU Usage", "lowMemoryService", "mediumMemoryService", "highMemoryService");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_IncludesPerformanceHighlights()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            // rustReferenceService: Lowest CPU, highest event CV (least stable events)
            new TestReportBuilder()
                .WithProcessName("rustReferenceService")
                .WithCpu(15.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(150.0)
                .WithEventsThroughput(1000.0, cv: 25.0)
                .WithApiThroughput(100.0, cv: 10.0)
                .Build(),

            // goReferenceService: Fastest events, lowest memory, highest API CV (least stable API)
            new TestReportBuilder()
                .WithProcessName("goReferenceService")
                .WithCpu(20.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(80.0)
                .WithEventsThroughput(2000.0, cv: 5.0)
                .WithApiThroughput(150.0, cv: 20.0)
                .Build(),

            // dotnet9ReferenceService: Fastest API, lowest event and API CV (not a highlight)
            new TestReportBuilder()
                .WithProcessName("dotnet9ReferenceService")
                .WithCpu(25.0)
                .WithPhaseTimestamps(OverTheSamples)
                .WithMemory(120.0)
                .WithEventsThroughput(1500.0, cv: 3.0)
                .WithApiThroughput(200.0, cv: 2.0)
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert
            Asserting.That(comparison)
                .Highlights(
                    "**Fastest Event Processing:** goReferenceService - 2000.00 events/s",
                    "**Fastest API Throughput:** dotnet9ReferenceService - 200.00 calls/s",
                    "**Lowest CPU per Event:** rustReferenceService - 0.037 ms",
                    "**Lowest CPU per API Call:** rustReferenceService - 0.100 ms",
                    "**Lowest Peak Memory Usage:** goReferenceService - 91.00 MiB")
                .DoesNotHighlight("Most Stable");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_ShouldNameTheSummaryAfterTheLatestRun()
    {
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var latest = new DateTime(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);
        var earlier = latest.AddHours(-2);
        IReadOnlyList<TestReport> reports =
        [
            new TestReportBuilder().WithProcessName("goReferenceService").WithTestDate(latest).Build(),
            new TestReportBuilder().WithProcessName("rustReferenceService").WithTestDate(earlier).Build(),
        ];
        try
        {
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            await Asserting.That(System.Reporting.ComparisonReportGenerator)
                .WritesTheComparisonAs(folder, toCompare, "test-report-20261217_090507-summary.md");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_OfReportsReadBack_ShouldCompareThem()
    {
        // The compare command's path: the reports' files are written, read back, then compared.
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var testDate = new DateTime(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);
        var later = testDate.AddMinutes(5);
        var go = new TestReportBuilder().WithProcessName("goReferenceService").WithTestDate(testDate).Build();
        var rust = new TestReportBuilder().WithProcessName("rustReferenceService").WithTestDate(later).Build();
        try
        {
            var outputFolder = System.FileSystem.OutputFolder(tempDir);
            await System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, go);
            await System.Reporting.ReportGenerator.GenerateReportAsync(outputFolder, rust);
            var folder = System.FileSystem.SourceFolder(tempDir);
            var loaded = (await System.Reporting.TestReportLoader.LoadFromFolderAsync(folder)).OrThrow();
            var toCompare = loaded.ToCompare();

            await Asserting.That(System.Reporting.ComparisonReportGenerator)
                .WritesTheComparisonAs(folder, toCompare, "test-report-20261217_091007-summary.md");
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }

    [Fact]
    public async Task GenerateComparisonReport_WhenTheFolderIsGone_ShouldFail()
    {
        // The folder existed when it was parsed, and is deleted before the comparison is written.
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var folder = System.FileSystem.SourceFolder(tempDir);
        Directory.Delete(tempDir);
        IReadOnlyList<TestReport> reports = [new TestReportBuilder().Build()];
        var toCompare = reports.ToCompare();

        await Asserting.That(System.Reporting.ComparisonReportGenerator)
            .FailsToWriteTheComparison(folder, toCompare, expectedReason: "Couldn't write the comparison");
    }

    [Fact]
    public async Task GenerateComparisonReport_ShouldShowTheDotNetVersion()
    {
        // Arrange
        var tempDir = System.FileSystem.CreateTempDirectory("comparison-report-test");
        var reports = new[]
        {
            new TestReportBuilder()
                .WithProcessName("testService")
                .Build()
        };

        try
        {
            // Act
            var folder = System.FileSystem.SourceFolder(tempDir);
            var toCompare = reports.ToCompare();
            var writing = System.Reporting.ComparisonReportGenerator.GenerateComparisonReportAsync(folder, toCompare);
            var comparison = await Asserting.That(writing).WritesAComparison();

            // Assert
            Asserting.That(comparison).ShowsTheDotNetVersion();
        }
        finally
        {
            System.FileSystem.CleanupTempDirectory(tempDir);
        }
    }
}
