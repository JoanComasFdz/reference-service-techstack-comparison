using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Integration tests of the warmup against a service that starts slowly, as a JIT runtime does.
/// </summary>
public sealed class OrchestratorWarmupTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    [Fact]
    public async Task RunTestAsync_WhenTheServiceStartsSlowly_ShouldWarmUpUntilFullSpeedAndCountTheTimeLost()
    {
        // 2 ms before the first answer, less before each next one, none from the 4,000th event: about 4 s lost, and the
        // first rate check (after 6,000 events) still sees the first window slower than the second.
        System.ReferenceService.StartsSlowly(TimeSpan.FromMilliseconds(2), events: 4000);
        await System.ReferenceService.IsRunningAsync();
        var tempPath = Path.GetTempPath();
        var runId = Guid.NewGuid();
        var resultsFolder = Path.Combine(tempPath, $"test-results-{runId:N}");
        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(100)
                .WithWarmupEventCount(30000)
                .WithWarmupApiCallCount(5)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(2))
                .WithServicePort(System.ReferenceService.Port)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();
            Asserting.That(report).WarmedUpEventsUntilSteady(lostSeconds: 2);
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
    }
}
