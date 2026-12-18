using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.Reporting.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Reporting.IntegrationTests;

/// <summary>
/// Detects the machine the tests run on with the detector for this platform, reading its real files and running its
/// real commands. The parsers of what they print are unit-tested with sample outputs in
/// <c>PerformanceTester.Reporting.Tests</c>.
/// </summary>
public sealed class SystemInfoDetectorTests : IntegrationTest
{
    public SystemInfoDetectorTests(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDescribeTheMachine()
    {
        await Asserting.That(System.Reporting.SystemInfoDetector).DescribesTheMachine();
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDescribeTheCpu()
    {
        await Asserting.That(System.Reporting.SystemInfoDetector).DescribesTheCpu();
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDescribeTheRam()
    {
        await Asserting.That(System.Reporting.SystemInfoDetector).DescribesTheRam();
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDescribeEachDisk()
    {
        await Asserting.That(System.Reporting.SystemInfoDetector).DescribesEachDisk();
    }

    [Fact]
    public async Task GetSystemInfoAsync_ShouldDetectTheMachineOnce()
    {
        await Asserting.That(System.Reporting.SystemInfoDetector).DetectsTheMachineOnce();
    }

    [Fact]
    public async Task GetSystemInfoAsync_OnLinux_ShouldNameTheDistribution()
    {
        if (!OperatingSystem.IsLinux())
        {
            Output.WriteLine("Skipping test - only runs on Linux");
            return;
        }

        await Asserting.That(System.Reporting.SystemInfoDetector).NamesTheLinuxDistribution();
    }
}
