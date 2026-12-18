using System.Diagnostics;
using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.Reporting.Commands;
using PerformanceTester.Reporting.ValueObjects;
using Xunit;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for Reporting integration tests.
/// Follows Asserting.That pattern (see CLAUDE.md).
/// </summary>
internal static class ReportingAssertions
{
    /// <summary>
    /// Asserts that the machine is described: an operating system this tester supports, a CPU with at least one
    /// processor, and some RAM. A part that can't be detected would be described as unknown (0 GB of RAM), so this
    /// also checks that the machine's files and commands were read.
    /// </summary>
    public static async Task DescribesTheMachine(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        string[] supported = ["Linux", "Windows"];

        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        Assert.Contains(systemInfo.Os, supported);
        Assert.NotEmpty(systemInfo.OsRelease);
        Assert.NotEmpty(systemInfo.OsVersion);
        Assert.True(systemInfo.Cpu.LogicalProcessors > 0);
        Assert.True(systemInfo.Ram.TotalGb > 0);
    }

    /// <summary>
    /// Asserts that the CPU's model is known and its processor counts are consistent: at least one of each, and no
    /// fewer logical processors than physical ones. The logical processors are the ones the runtime sees.
    /// </summary>
    public static async Task DescribesTheCpu(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        var cpu = systemInfo.Cpu;
        Assert.NotEmpty(cpu.Model);
        Assert.NotEqual("Unknown CPU", cpu.Model);
        Assert.Equal(Environment.ProcessorCount, cpu.LogicalProcessors);
        Assert.True(cpu.PhysicalProcessors > 0);
        Assert.True(cpu.LogicalProcessors >= cpu.PhysicalProcessors);
    }

    /// <summary>
    /// Asserts that the RAM's size is within reasonable bounds (0 &lt; GB &lt; 10000).
    /// </summary>
    public static async Task DescribesTheRam(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        Assert.InRange(systemInfo.Ram.TotalGb, 0.01, 9999.99);
    }

    /// <summary>
    /// Asserts that each disk listed has a name, a size ("931.5G", "1.9T": with a point in every culture) and a type.
    /// The machine may have no disk large enough to be listed.
    /// </summary>
    public static async Task DescribesEachDisk(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        Assert.All(systemInfo.Disks, disk =>
        {
            Assert.NotEmpty(disk.Name);
            Assert.Matches(@"^\d+\.\d[GT]$", disk.Size);
            Assert.NotEmpty(disk.Type);
        });
    }

    /// <summary>
    /// Asserts that the machine is detected once: every call returns the same description.
    /// </summary>
    public static async Task DetectsTheMachineOnce(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var first = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        var second = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        Assert.Same(first, second);
    }

    /// <summary>
    /// Asserts that, on Linux, the release is the distribution's name from <c>/etc/os-release</c> ("Ubuntu 24.04.5
    /// LTS"), not the kernel's version it falls back to.
    /// </summary>
    public static async Task NamesTheLinuxDistribution(this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        string[] distributions = ["Ubuntu", "Debian", "Fedora", "CentOS", "Rocky", "Alma", "RHEL", "Arch", "Alpine", "openSUSE"];

        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();
        Assert.DoesNotMatch(@"^\d+\.\d+\.\d+(\.\d+)?$", systemInfo.OsRelease);
        Assert.Contains(distributions, distribution => systemInfo.OsRelease.Contains(distribution, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Asserts that running <paramref name="fileName"/> with <paramref name="arguments"/> returns what it printed.
    /// </summary>
    public static async Task PrintsWhenRun(
        this AssertingThat<CommandRunner> assertingThat,
        string fileName,
        string arguments,
        string expectedOutput)
    {
        var timeout = TimeSpan.FromSeconds(5);

        var run = await assertingThat.InstanceToAssert.RunAsync(fileName, arguments, timeout);
        var output = run.OrThrow();
        Assert.Equal(expectedOutput, output);
    }

    /// <summary>
    /// Asserts that running <paramref name="fileName"/> with <paramref name="arguments"/> fails with
    /// <paramref name="expectedReason"/> within <paramref name="timeout"/> (and a little more): a failure value, not
    /// an exception.
    /// </summary>
    public static async Task FailsWhenRun(
        this AssertingThat<CommandRunner> assertingThat,
        string fileName,
        string arguments,
        TimeSpan timeout,
        string expectedReason)
    {
        var slack = TimeSpan.FromSeconds(5);
        var stopwatch = Stopwatch.StartNew();

        var run = await assertingThat.InstanceToAssert.RunAsync(fileName, arguments, timeout);
        var failure = Assert.IsType<Result<string, string>.Failure>(run);
        Assert.Contains(expectedReason, failure.Error);
        Assert.True(stopwatch.Elapsed < timeout + slack, $"It took {stopwatch.Elapsed}");
    }

    /// <summary>
    /// Asserts that the comparison of <paramref name="reports"/> is written to <paramref name="folder"/> as
    /// <paramref name="expectedFileName"/>, and lists every run's service.
    /// </summary>
    public static async Task WritesTheComparisonAs(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        ReportsToCompare reports,
        string expectedFileName)
    {
        var expectedPath = Path.Combine(folder.Value, expectedFileName);
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var path = written.OrThrow().Value;
        Assert.Equal(expectedPath, path);
        var markdown = await File.ReadAllTextAsync(path);
        Assert.All(reports.Value, report => Assert.Contains($"| {report.MonitoredProcess.Name} |", markdown));
    }

    /// <summary>
    /// Asserts that writing the comparison to <paramref name="folder"/> fails with <paramref name="expectedReason"/>:
    /// a failure value, not an exception.
    /// </summary>
    public static async Task FailsToWriteTheComparison(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        ReportsToCompare reports,
        string expectedReason)
    {
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var failure = Assert.IsType<Result<FilePath, string>.Failure>(written);
        Assert.Contains(expectedReason, failure.Error);
    }
}
