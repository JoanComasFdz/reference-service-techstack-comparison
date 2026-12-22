using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Checks the report's counts and event rate against what the fake reference service itself counted and timed: the
/// events it received and answered, the reads and writes it served. A tester that miscounted, or timed the wrong
/// window, would still pass the other tests' checks that its numbers exist and are in order.
/// </summary>
public sealed class OrchestratorKnownValuesTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    private const int Events = 1_000;
    private const int WarmupEvents = 50;
    private const int WarmupCalls = 5;
    private const int Workers = 2;

    [Fact]
    public async Task RunTestAsync_ShouldReportWhatTheServiceCounted()
    {
        // Arrange - 2 ms per event: the event test lasts a few seconds, so its rate can be compared.
        var service = System.ReferenceService;
        service.TakesToAnswer(TimeSpan.FromMilliseconds(2));
        await service.IsRunningAsync();
        var resultsFolder = $"./test-results-{Guid.NewGuid():N}";
        var config = new TestConfigurationBuilder()
            .WithEventCount(Events)
            .WithWarmupEventCount(WarmupEvents)
            .WithWarmupApiCallCount(WarmupCalls)
            .WithApiWorkers(Workers)
            .WithApiDuration(TimeSpan.FromSeconds(3))
            .WithServicePort(service.Port)
            .WithResultsFolder(resultsFolder)
            .Build();

        try
        {
            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert
            Asserting.That(service)
                .AnsweredEveryEventTheTesterPublished(report, WarmupEvents)
                .AnsweredAtTheRateTheTesterReports(report)
                .ServedTheReadsTheTesterCounted(report, WarmupCalls)
                .ConfirmedTheWritesTheTesterCounted(report, WarmupCalls);
        }
        finally
        {
            await service.DiesAsync();
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
    }
}
