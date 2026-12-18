using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests.Commands;

/// <summary>
/// Runs real commands with the runner the detectors use for <c>lsblk</c> and PowerShell: what they print comes back,
/// and every way they can fail is a failure value. The commands are Linux's; on Windows the tests are skipped.
/// </summary>
public sealed class CommandRunnerTests : IntegrationTest
{
    private static readonly TimeSpan FiveSeconds = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

    public CommandRunnerTests(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task RunAsync_ShouldReturnWhatTheCommandPrinted()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(System.Reporting.CommandRunner).PrintsWhenRun("sh", "-c \"echo sda 1 disk\"", "sda 1 disk\n");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandIsNotInstalled_ShouldFail()
    {
        await Asserting.That(System.Reporting.CommandRunner)
            .FailsWhenRun("no-such-command-7d", string.Empty, FiveSeconds, "couldn't be started");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandFails_ShouldFailWithWhatItSaid()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(System.Reporting.CommandRunner)
            .FailsWhenRun("sh", "-c \"echo denied >&2; exit 3\"", FiveSeconds, "exited with 3: denied");
    }

    [Fact]
    public async Task RunAsync_WhenTheCommandTakesTooLong_ShouldStopItAndFail()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        await Asserting.That(System.Reporting.CommandRunner)
            .FailsWhenRun("sleep", "30", OneSecond, "timed out after 1s");
    }
}
