using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Checks the CPU time per event the report ranks against a known cost: the fake reference service keeps a core busy
/// for a fixed time before it answers each event, so the report must divide at least that much CPU, and not much more,
/// by the events. A tester that read the CPU time of the wrong window, or divided it by the wrong count, would be far off.
/// </summary>
/// <remarks>
/// The fake runs in the test's own process, so the CPU time the tester reads is this process's: the burn, plus the
/// fake's answers and the tester's own work, which <see cref="MostOverheadShare"/> allows.
/// </remarks>
public sealed class OrchestratorKnownCpuTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    private const int Events = 200;
    private const double BurnMs = 5;
    private static readonly TimeSpan Burn = TimeSpan.FromMilliseconds(BurnMs);

    /// <summary>
    /// The most CPU this process may add per event, as a share of the burn: publishing, answering and tracking each
    /// event (under 1 ms without a burn), and the process's background (its monitors, the RabbitMQ client, the test
    /// host), which costs CPU every second the event test lasts, and the burn makes it last longer: about 7.5 ms in all
    /// on a 4-core machine. Reading the API test's window too would add more than that.
    /// </summary>
    private const double MostOverheadShare = 1;

    // A known load only while nothing else competes for the cores: CI runs these alone (Category=KnownLoad).
    [Fact]
    [Trait("Category", "KnownLoad")]
    public async Task RunTestAsync_WhenTheServiceBurnsAKnownCpuTimePerEvent_ShouldReportAboutThatPerEvent()
    {
        // Arrange - 5 ms of CPU per event: 1 s for the event test, 100 steps of the 10 ms CPU clock.
        var service = System.ReferenceService;
        service.BurnsCpuPerEvent(Burn);
        await service.IsRunningAsync();
        var resultsFolder = $"./test-results-{Guid.NewGuid():N}";
        var config = new TestConfigurationBuilder()
            .WithEventCount(Events)
            .WithWarmupEventCount(10)
            .WithWarmupApiCallCount(5)
            .WithApiDuration(TimeSpan.FromSeconds(2))
            .WithServicePort(service.Port)
            .WithResultsFolder(resultsFolder)
            .Build();

        try
        {
            // Act
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert - the burn, less what a busy machine took from the spin (10 %), plus at most the process's overhead
            var minimumMs = BurnMs * 0.9;
            var maximumMs = BurnMs * (1 + MostOverheadShare);
            Asserting.That(report).SpentCpuPerEventBetween(minimumMs, maximumMs);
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
