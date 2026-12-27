using JoanComasFdz.AssertingThat;
using Xunit;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the <see cref="IMachineDetector"/> for this platform, detecting the machine the tests run on.
/// </summary>
internal static class MachineDetectorAssertions
{
    /// <summary>
    /// Asserts that the machine is described: an operating system this tester supports, a CPU with at least one
    /// processor, and some RAM. A part that can't be detected would be described as unknown (0 GB of RAM), so this
    /// also checks that the machine's files and commands were read.
    /// </summary>
    public static async Task DescribesTheMachine(this AssertingThat<IMachineDetector> assertingThat)
    {
        string[] supported = ["Linux", "Windows"];

        var machine = await assertingThat.InstanceToAssert.GetMachineAsync();
        Assert.Contains(machine.Os, supported);
        Assert.NotEmpty(machine.OsRelease);
        Assert.NotEmpty(machine.OsVersion);
        Assert.True(machine.Cpu.LogicalProcessors > 0);
        var totalGb = machine.Ram.Match(
            some => some.Value.TotalGb,
            none => 0.0);
        Assert.True(totalGb > 0, "The RAM couldn't be read.");
    }

    /// <summary>
    /// Asserts that the CPU's model is known and its processor counts are consistent: at least one of each, and no
    /// fewer logical processors than physical ones. The logical processors are the ones the runtime sees.
    /// </summary>
    public static async Task DescribesTheCpu(this AssertingThat<IMachineDetector> assertingThat)
    {
        var machine = await assertingThat.InstanceToAssert.GetMachineAsync();
        var cpu = machine.Cpu;
        Assert.NotEmpty(cpu.Model);
        Assert.NotEqual("Unknown CPU", cpu.Model);
        Assert.Equal(Environment.ProcessorCount, cpu.LogicalProcessors);
        Assert.True(cpu.PhysicalProcessors > 0);
        Assert.True(cpu.LogicalProcessors >= cpu.PhysicalProcessors);
    }

    /// <summary>
    /// Asserts that the RAM's size is within reasonable bounds (0 &lt; GB &lt; 10000).
    /// </summary>
    public static async Task DescribesTheRam(this AssertingThat<IMachineDetector> assertingThat)
    {
        var machine = await assertingThat.InstanceToAssert.GetMachineAsync();
        var totalGb = machine.Ram.Match(
            some => some.Value.TotalGb,
            none => 0.0);
        Assert.InRange(totalGb, 0.01, 9999.99);
    }

    /// <summary>
    /// Asserts that each disk listed has a name, a size ("931.5G", "1.9T": with a point in every culture) and a type.
    /// The machine may have no disk large enough to be listed.
    /// </summary>
    public static async Task DescribesEachDisk(this AssertingThat<IMachineDetector> assertingThat)
    {
        var machine = await assertingThat.InstanceToAssert.GetMachineAsync();
        Assert.All(machine.Disks, disk =>
        {
            Assert.NotEmpty(disk.Name);
            Assert.Matches(@"^\d+\.\d[GT]$", disk.Size);
            Assert.NotEmpty(disk.Type);
        });
    }

    /// <summary>
    /// Asserts that the machine is detected once: every call returns the same description.
    /// </summary>
    public static async Task DetectsTheMachineOnce(this AssertingThat<IMachineDetector> assertingThat)
    {
        var first = await assertingThat.InstanceToAssert.GetMachineAsync();
        var second = await assertingThat.InstanceToAssert.GetMachineAsync();
        Assert.Same(first, second);
    }

    /// <summary>
    /// Asserts that, on Linux, the release is the distribution's name from <c>/etc/os-release</c> ("Ubuntu 24.04.5
    /// LTS"), not the kernel's version it falls back to.
    /// </summary>
    public static async Task NamesTheLinuxDistribution(this AssertingThat<IMachineDetector> assertingThat)
    {
        string[] distributions = ["Ubuntu", "Debian", "Fedora", "CentOS", "Rocky", "Alma", "RHEL", "Arch", "Alpine", "openSUSE"];

        var machine = await assertingThat.InstanceToAssert.GetMachineAsync();
        Assert.DoesNotMatch(@"^\d+\.\d+\.\d+(\.\d+)?$", machine.OsRelease);
        Assert.Contains(distributions, distribution => machine.OsRelease.Contains(distribution, StringComparison.OrdinalIgnoreCase));
    }
}
