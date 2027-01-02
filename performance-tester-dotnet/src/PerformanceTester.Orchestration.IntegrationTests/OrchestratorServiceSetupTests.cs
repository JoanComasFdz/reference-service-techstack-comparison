using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// A run whose profile has the tester start the service and seed its database. The service the run measures is the
/// fake reference service, already listening; the one the profile starts is a <c>sh</c> script that only prints that it
/// is ready and that it was stopped: the run finds the service by its port, as it would a real one the profile
/// started.
/// </summary>
public sealed class OrchestratorServiceSetupTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    private const string Script = "trap 'echo stopped; exit 0' TERM; echo ready; while true; do sleep 0.1; done";

    [Fact]
    public async Task ARunThatStartsAndSeedsTheService_CountsOnlyTheRowsTheServiceStoredAndStopsIt()
    {
        var service = System.ReferenceService;
        await service.IsRunningAsync();
        var folder = Directory.CreateTempSubdirectory("service-setup-test-").FullName;
        var seedPath = Path.Combine(folder, "seed.sql");
        await File.WriteAllTextAsync(seedPath, "CREATE TABLE IF NOT EXISTS seeded_devices (id int); INSERT INTO seeded_devices VALUES (1), (2), (3);");
        var profile = BuildProfile(folder, seedPath);
        var resultsFolder = Path.Combine(folder, "results");
        var config = new TestConfigurationBuilder()
            .WithEventCount(100)
            .WithApiDuration(TimeSpan.FromSeconds(2))
            .WithServicePort(service.Port)
            .WithResultsFolder(resultsFolder)
            .WithProfile(profile)
            .Build();
        var results = new ResultsFolder(resultsFolder);

        try
        {
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            Asserting.That(report).StoredEveryEventAndWrite();
            Asserting.That(results).HoldsAServiceLogShowing("ready", "[performance-tester] Stopping the service", "stopped");
        }
        finally
        {
            await service.DiesAsync();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task ARunWhoseServiceExitsBeforeItListens_FailsInSetupAsSoonAsItExits()
    {
        // The start timeout is a minute: the run fails with the service's exit code well before it, not with
        // "No service found" once it has passed.
        System.ReferenceService.IsNotRunning();
        var folder = Directory.CreateTempSubdirectory("service-setup-test-").FullName;
        var profile = BuildCrashingProfile(folder);
        var resultsFolder = Path.Combine(folder, "results");
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(System.ReferenceService.Port)
            .WithResultsFolder(resultsFolder)
            .WithProfile(profile)
            .Build();
        var results = new ResultsFolder(resultsFolder);

        try
        {
            var run = System.Orchestration.RunTestAsync(config);
            var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);

            Asserting.That(failure)
                .Mentions("The service exited with 4 before it was ready");
            Asserting.That(results).HoldsAServiceLogShowing("crashing");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ServiceProfile BuildCrashingProfile(string folder)
    {
        var command = CommandName.Parse("sh").OrThrow();
        var workingFolder = WorkingFolder.Parse(folder).OrThrow();
        IReadOnlyList<string> arguments = ["-c", "echo crashing; sleep 0.5; exit 4"];
        var start = new LaunchCommand(command, arguments, workingFolder);
        var timeout = StartTimeout.Parse("60s").OrThrow();
        var noReadyLine = new Option<ReadyLine>.None();
        var noSeed = new Option<SeedFile>.None();
        var setup = new ServiceSetup([], start, [], noReadyLine, timeout, noSeed);
        var service = new Option<ServiceSetup>.Some(setup);
        return ServiceProfile.Reference with { Service = service };
    }

    private static ServiceProfile BuildProfile(string folder, string seedPath)
    {
        var command = CommandName.Parse("sh").OrThrow();
        var workingFolder = WorkingFolder.Parse(folder).OrThrow();
        IReadOnlyList<string> arguments = ["-c", Script];
        var start = new LaunchCommand(command, arguments, workingFolder);
        var readyLine = ReadyLine.Parse("ready").OrThrow();
        var timeout = StartTimeout.Parse("10s").OrThrow();
        var seedFile = SeedFile.Parse(seedPath).OrThrow();
        var ready = new Option<ReadyLine>.Some(readyLine);
        var seed = new Option<SeedFile>.Some(seedFile);
        var setup = new ServiceSetup([], start, [], ready, timeout, seed);
        var service = new Option<ServiceSetup>.Some(setup);
        return ServiceProfile.Reference with { Service = service };
    }
}
