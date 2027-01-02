using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Setup.IntegrationTests.Infrastructure;
using PerformanceTester.Setup.ValueObjects;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Setup.IntegrationTests;

public sealed class ServiceLauncherTests(ITestOutputHelper output) : IntegrationTest(output), IDisposable
{
    // Prints "stopped" when it gets SIGTERM, so its log shows it was stopped the way a service expects.
    private const string StoppableService = "trap 'echo stopped; exit 0' TERM; echo \"database $DB_NAME\"; echo listening; while true; do sleep 0.1; done";

    private readonly string _folder = Directory.CreateTempSubdirectory("launch-test-").FullName;

    [Fact]
    public async Task AServiceThatPrintsItsReadyLine_RunsWithItsEnvironmentUntilItIsStopped()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running(StoppableService)
            .WithEnvironment("DB_NAME", "{{postgres.database}}")
            .ReadyWhenItPrints("listening")
            .Build();
        var logFile = ToLogFile();

        var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);
        await service.StopAsync();

        var log = await File.ReadAllTextAsync(logFile.Value);
        Assert.Contains("database launch_db", log);
        Assert.Contains("[performance-tester] Stopping the service", log);
        Assert.Contains("stopped", log);
    }

    [Fact]
    public async Task AServiceThatStartedAChild_StopsWithItsChild()
    {
        // The child writes a line every 100 ms to its own file, and holds the service's output open: stopping the
        // service must neither wait for it nor leave it running.
        var launch = new ServiceLaunchBuilder(_folder)
            .Running("(while true; do echo alive >> child.txt; sleep 0.1; done) & echo listening; wait")
            .ReadyWhenItPrints("listening")
            .Build();
        var logFile = ToLogFile();
        var childFile = Path.Combine(_folder, "child.txt");

        var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);
        await service.StopAsync();

        var linesWhenStopped = File.ReadAllLines(childFile).Length;
        await Task.Delay(500);
        var linesLater = File.ReadAllLines(childFile).Length;
        Assert.Equal(linesWhenStopped, linesLater);
    }

    [Fact]
    public async Task BuildSteps_RunInOrderBeforeTheServiceStarts()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .BuiltWith("echo first > built.txt")
            .BuiltWith("echo second >> built.txt")
            .Running("cat built.txt; echo listening; sleep 600")
            .ReadyWhenItPrints("listening")
            .Build();
        var logFile = ToLogFile();

        await using var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);

        var log = await File.ReadAllTextAsync(logFile.Value);
        var first = log.IndexOf("first", StringComparison.Ordinal);
        var second = log.IndexOf("second", StringComparison.Ordinal);
        Assert.InRange(first, 0, second);
    }

    [Fact]
    public async Task ABuildStepThatFails_FailsWithItsExitCodeAndNeverStartsTheService()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .BuiltWith("exit 3")
            .Running("echo started; sleep 600")
            .Build();
        var logFile = ToLogFile();

        await Asserting.That(System.ServiceLauncher).FailsToLaunch(launch, logFile, "The build step sh -c \"exit 3\" exited with 3");

        var log = await File.ReadAllTextAsync(logFile.Value);
        Assert.DoesNotContain("started", log);
    }

    [Fact]
    public async Task AServiceThatExitsBeforeItsReadyLine_FailsNamingTheLog()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running("echo starting; exit 2")
            .ReadyWhenItPrints("listening")
            .Build();
        var logFile = ToLogFile();
        var expected = $"The service exited with 2 before printing 'listening'; its output is in {logFile}";

        await Asserting.That(System.ServiceLauncher).FailsToLaunch(launch, logFile, expected);
    }

    [Fact]
    public async Task AServiceThatNeverPrintsItsReadyLine_FailsAfterItsStartTimeout()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running(StoppableService)
            .ReadyWhenItPrints("never printed")
            .WithStartTimeout("1s")
            .Build();
        var logFile = ToLogFile();
        var expected = $"The service didn't print 'never printed' within 1s; its output is in {logFile}";

        await Asserting.That(System.ServiceLauncher).FailsToLaunch(launch, logFile, expected);

        var log = await File.ReadAllTextAsync(logFile.Value);
        Assert.Contains("stopped", log);
    }

    [Fact]
    public async Task AServiceWithoutAReadyLine_RunsAsSoonAsItStarts()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running(StoppableService)
            .Build();
        var logFile = ToLogFile();

        var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);
        await service.StopAsync();
        await service.StopAsync();

        var log = await File.ReadAllTextAsync(logFile.Value);
        Assert.Contains("[performance-tester] $ sh -c", log);
    }

    [Fact]
    public async Task AServiceThatExitsWhileWorkWaitsForIt_FailsTheWorkWithItsExitCode()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running("sleep 0.3; exit 5")
            .Build();
        var logFile = ToLogFile();
        var expected = $"The service exited with 5 before it was ready; its output is in {logFile}";

        await using var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);

        await Asserting.That(service).CancelsWorkOnceItExits(WaitForeverAsync, expected);
    }

    [Fact]
    public async Task WorkThatEndsWhileTheServiceRuns_ReturnsWhatTheWorkReturned()
    {
        var launch = new ServiceLaunchBuilder(_folder)
            .Running(StoppableService)
            .Build();
        var logFile = ToLogFile();

        await using var service = await Asserting.That(System.ServiceLauncher).Launches(launch, logFile);

        await Asserting.That(service).ReturnsWhatTheWorkReturned(ReturnAnswerAsync, 42);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static async Task<Result<int, string>> WaitForeverAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return new Result<int, string>.Success(0);
    }

    private static Task<Result<int, string>> ReturnAnswerAsync(CancellationToken cancellationToken)
    {
        var answer = new Result<int, string>.Success(42);
        return Task.FromResult<Result<int, string>>(answer);
    }

    private ServiceLogFile ToLogFile()
    {
        var path = Path.Combine(_folder, "logs", "service.log");
        return ServiceLogFile.Parse(path).OrThrow();
    }
}
