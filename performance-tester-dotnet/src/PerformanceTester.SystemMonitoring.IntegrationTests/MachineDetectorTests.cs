using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.SystemMonitoring.IntegrationTests;

/// <summary>
/// Detects the machine the tests run on with the detector for this platform, reading its real files and running its
/// real commands. The parsers of what they print are unit-tested with sample outputs in
/// <c>PerformanceTester.SystemMonitoring.Tests</c>.
/// </summary>
public sealed class MachineDetectorTests : IntegrationTest
{
    public MachineDetectorTests(ITestOutputHelper output) : base(output)
    {
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        System.CreateSystemMonitoring();
    }

    [Fact]
    public async Task GetMachineAsync_ShouldDescribeTheMachine()
    {
        await Asserting.That(System.SystemMonitoring.MachineDetector).DescribesTheMachine();
    }

    [Fact]
    public async Task GetMachineAsync_ShouldDescribeTheCpu()
    {
        await Asserting.That(System.SystemMonitoring.MachineDetector).DescribesTheCpu();
    }

    [Fact]
    public async Task GetMachineAsync_ShouldDescribeTheRam()
    {
        await Asserting.That(System.SystemMonitoring.MachineDetector).DescribesTheRam();
    }

    [Fact]
    public async Task GetMachineAsync_ShouldDescribeEachDisk()
    {
        await Asserting.That(System.SystemMonitoring.MachineDetector).DescribesEachDisk();
    }

    [Fact]
    public async Task GetMachineAsync_ShouldDetectTheMachineOnce()
    {
        await Asserting.That(System.SystemMonitoring.MachineDetector).DetectsTheMachineOnce();
    }

    [Fact]
    public async Task GetMachineAsync_OnLinux_ShouldNameTheDistribution()
    {
        if (!OperatingSystem.IsLinux())
        {
            Output.WriteLine("Skipping test - only runs on Linux");
            return;
        }

        await Asserting.That(System.SystemMonitoring.MachineDetector).NamesTheLinuxDistribution();
    }
}
