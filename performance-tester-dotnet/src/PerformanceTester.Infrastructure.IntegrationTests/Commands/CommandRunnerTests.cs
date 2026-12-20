using JoanComasFdz.AssertingThat;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;
using Xunit;

namespace PerformanceTester.Infrastructure.IntegrationTests.Commands;

/// <summary>
/// Runs real commands with the runner that service discovery and the machine detectors use: what they print comes
/// back, and every way they can fail is a failure value. The commands are Linux's; on Windows the tests are skipped.
/// No container is needed.
/// </summary>
public sealed class CommandRunnerTests
{
    private static readonly TimeSpan FiveSeconds = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    private readonly CommandRunner _runner = new();

    [Fact]
    public async Task RunAsync_ShouldReturnWhatTheCommandPrinted()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(_runner).PrintsWhenRun("sh", "-c \"echo sda 1 disk\"", "sda 1 disk\n");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandIsNotInstalled_ShouldFail()
    {
        await Asserting.That(_runner)
            .FailsWhenRun("no-such-command-7d", string.Empty, FiveSeconds, "couldn't be started");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandFails_ShouldFailWithWhatItSaid()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(_runner)
            .FailsWhenRun("sh", "-c \"echo denied >&2; exit 3\"", FiveSeconds, "exited with 3: denied");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandTakesTooLong_ShouldStopItAndFail()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(_runner)
            .FailsWhenRun("sleep", "30", OneSecond, "timed out after 1s");
    }
}
