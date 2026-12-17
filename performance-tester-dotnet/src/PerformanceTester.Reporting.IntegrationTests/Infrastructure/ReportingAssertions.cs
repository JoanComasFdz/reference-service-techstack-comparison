using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting;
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
    /// Asserts that system information was detected successfully.
    /// </summary>
    public static async Task HasSystemInfo(
        this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();

        Assert.NotNull(systemInfo);
        Assert.NotNull(systemInfo.Os);
        Assert.NotNull(systemInfo.OsVersion);
        Assert.NotNull(systemInfo.Cpu);
        Assert.True(systemInfo.Cpu.LogicalProcessors > 0);
        Assert.NotNull(systemInfo.Ram);
        Assert.True(systemInfo.Ram.TotalGb > 0);
    }

    /// <summary>
    /// Asserts that CPU information has all fields populated with consistent values.
    /// Validates model name exists, processor counts are positive, and logical >= physical.
    /// </summary>
    public static async Task HasPopulatedCpuInfoWithConsistentProcessorCounts(
        this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();

        Assert.NotNull(systemInfo);
        Assert.NotNull(systemInfo.Cpu);
        Assert.NotEmpty(systemInfo.Cpu.Model);
        Assert.True(systemInfo.Cpu.LogicalProcessors > 0);
        Assert.True(systemInfo.Cpu.PhysicalProcessors > 0);
        Assert.True(systemInfo.Cpu.LogicalProcessors >= systemInfo.Cpu.PhysicalProcessors);
    }

    /// <summary>
    /// Asserts that RAM information has total GB within reasonable bounds (0 < totalGb < 10000).
    /// </summary>
    public static async Task HasRamInfoWithReasonableTotalGb(
        this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();

        Assert.NotNull(systemInfo);
        Assert.NotNull(systemInfo.Ram);
        Assert.True(systemInfo.Ram.TotalGb > 0);
        Assert.True(systemInfo.Ram.TotalGb < 10000); // Reasonable upper bound
    }

    /// <summary>
    /// Asserts that disk information has all required fields populated.
    /// Validates each disk has non-empty name, size, and type.
    /// </summary>
    public static async Task HasDisksWithPopulatedFieldsAndPositiveSizes(
        this AssertingThat<ISystemInfoDetector> assertingThat)
    {
        var systemInfo = await assertingThat.InstanceToAssert.GetSystemInfoAsync();

        Assert.NotNull(systemInfo);
        Assert.NotNull(systemInfo.Disks);

        foreach (var disk in systemInfo.Disks)
        {
            Assert.NotEmpty(disk.Name);
            Assert.NotEmpty(disk.Size);
            Assert.NotEmpty(disk.Type);
        }
    }

    /// <summary>
    /// Asserts that the comparison of <paramref name="reports"/> is written to <paramref name="folder"/> as
    /// <paramref name="expectedFileName"/>, and lists every run's service.
    /// </summary>
    public static async Task WritesTheComparisonAs(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        IReadOnlyList<TestReport> reports,
        string expectedFileName)
    {
        var expectedPath = Path.Combine(folder.Value, expectedFileName);
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var path = written.OrThrow();
        Assert.Equal(expectedPath, path);
        var markdown = await File.ReadAllTextAsync(path);
        Assert.All(reports, report => Assert.Contains($"| {report.MonitoredProcess.Name} |", markdown));
    }

    /// <summary>
    /// Asserts that writing the comparison to <paramref name="folder"/> fails with <paramref name="expectedReason"/>:
    /// a failure value, not an exception.
    /// </summary>
    public static async Task FailsToWriteTheComparison(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        IReadOnlyList<TestReport> reports,
        string expectedReason)
    {
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var failure = Assert.IsType<Result<string, string>.Failure>(written);
        Assert.Contains(expectedReason, failure.Error);
    }

    /// <summary>
    /// Asserts that comparing no reports throws <see cref="ArgumentException"/>: there is nothing to compare, and the
    /// caller checks it first.
    /// </summary>
    public static async Task ThrowsArgumentExceptionForNoReports(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder)
    {
        IReadOnlyList<TestReport> none = [];
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, none));
        Assert.Contains("cannot be empty", exception.Message);
    }
}
