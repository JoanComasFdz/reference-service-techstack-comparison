using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Tests that validate the structure and schema of TestReport data.
/// These tests verify that reports have all required fields populated with valid values.
/// Port range: 9940-9949 (using ports 9940, 9941, 9942, 9943, 9944)
/// </summary>
public sealed class OrchestratorSchemaValidationTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Test 5.2: Verifies that the main report has all required fields populated correctly.
    /// Validates TestDate, TotalRuntimeSeconds, System, MonitoredProcess, Configuration, and Results.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_MainReport_ShouldHaveRequiredFields()
    {
        // Arrange
        const int testPort = 9940;
        const int eventCount = 100;
        const int warmupEventCount = 20;

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-schema-5.2-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert
            Asserting.That(report)
                .HasEveryRequiredField(eventCount)
                .DescribesTheSystem()
                .DiscoveredTheService();

            // Cleanup results folder
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 5.3: Verifies that phase timestamps are in chronological order.
    /// Validates that Phase1Start &lt; Phase1End, Phase2Start &lt; Phase2End, Phase3Start &lt; Phase3End,
    /// and that phases 1 and 2 run concurrently while phase 3 starts after phase 2.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_PhaseTimestamps_ShouldBeChronological()
    {
        // Arrange
        const int testPort = 9941;
        const int eventCount = 100;
        const int warmupEventCount = 20;

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-schema-5.3-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert - each phase ends after it starts; phases 1 and 2 overlap; phase 3 starts after phase 2
            Asserting.That(report).HasChronologicalPhaseTimestamps();

            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 5.4: Verifies that throughput samples are chronologically ordered.
    /// Each sample's ElapsedSeconds should be >= the previous sample's ElapsedSeconds.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_ThroughputSamples_ShouldBeChronologicallyOrdered()
    {
        // Arrange
        const int testPort = 9942;
        const int eventCount = 100;
        const int warmupEventCount = 20;

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-schema-5.4-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert
            Asserting.That(report).HasChronologicalThroughputSamples();

            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 5.5: Verifies that throughput samples have valid, positive intervals.
    /// </summary>
    /// <remarks>
    /// This test validates the deterministic properties of throughput sampling:
    /// 1. Multiple samples are collected during a test run
    /// 2. All intervals between samples are positive (time moves forward)
    /// 3. Intervals are within a reasonable range (not stuck at 0, not absurdly large)
    ///
    /// Note: We intentionally do NOT test for exact 500ms intervals because:
    /// - The 500ms interval is an implementation detail, not a business requirement
    /// - Timing-based assertions are inherently non-deterministic due to system load,
    ///   container scheduling, k6 startup overhead, and GC pauses
    /// - Small sample counts make percentage thresholds statistically meaningless
    ///
    /// If precise interval timing needs testing, it should be done via unit tests
    /// with mocked timers, not integration tests.
    /// </remarks>
    [Fact]
    public async Task RunTestAsync_ThroughputSamples_ShouldHavePositiveIntervals()
    {
        // Arrange
        const int testPort = 9943;
        const int eventCount = 100;
        const int warmupEventCount = 20;

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-schema-5.5-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert - API throughput samples move forward in time, at most 10 seconds apart (sanity check)
            Asserting.That(report).SampledApiThroughputAtIntervalsOfAtMost(TimeSpan.FromSeconds(10));

            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 5.6: Verifies that resource metrics have positive/non-negative values.
    /// Validates ProcessResourceSamples, RabbitMqResourceSamples, and PostgresResourceSamples.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_ResourceMetrics_ShouldHavePositiveValues()
    {
        // Arrange
        const int testPort = 9944;
        const int eventCount = 100;
        const int warmupEventCount = 20;

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-schema-5.6-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert
            Asserting.That(report)
                .MonitoredEveryResource()
                .HasNoNegativeResourceSample();

            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }
}
