using Docker.DotNet.Models;
using PerformanceTester.DockerMonitoring.Stats;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Tests.Stats;

public sealed class DockerStatsTests
{
    private static readonly ContainerId Id = ContainerId.Parse("abc123").OrThrow();
    private static readonly NonEmptyString RabbitMq = RabbitMqContainerName.Parse("performance-tester-rabbitmq").OrThrow();
    private static readonly DateTime ReadAt = new(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);

    private static CPUStats Cpu(ulong totalUsage, ulong systemUsage, uint onlineCpus, IList<ulong>? perCpuUsage = null)
    {
        var usage = new CPUUsage { TotalUsage = totalUsage, PercpuUsage = perCpuUsage };
        return new CPUStats { CPUUsage = usage, SystemUsage = systemUsage, OnlineCPUs = onlineCpus };
    }

    // By default: 200 of 1,000 system ticks on 4 CPUs = 80%. Memory: 256 MiB, with no breakdown.
    private static ContainerStatsResponse Stats(
        ulong cpuDelta = 200,
        ulong systemDelta = 1_000,
        ulong previousSystemUsage = 1_000,
        IDictionary<string, ulong>? memoryBreakdown = null)
    {
        var current = Cpu(totalUsage: 100 + cpuDelta, systemUsage: previousSystemUsage + systemDelta, onlineCpus: 4);
        var previous = Cpu(totalUsage: 100, systemUsage: previousSystemUsage, onlineCpus: 4);
        var memory = new MemoryStats { Usage = 256 * 1024 * 1024, Stats = memoryBreakdown };
        return new ContainerStatsResponse
        {
            ID = "abc123",
            CPUStats = current,
            PreCPUStats = previous,
            MemoryStats = memory,
        };
    }

    [Fact]
    public void CalculateCpuPercent_ShouldScaleTheCpuShareByTheOnlineCpus()
    {
        var stats = Stats();
        var percent = DockerStats.CalculateCpuPercent(stats);
        Assert.Equal(80.0, percent);
    }

    [Fact]
    public void CalculateCpuPercent_WhenTheCpuUsageDidNotGrow_ShouldBeZero()
    {
        var stats = Stats(cpuDelta: 0);
        var percent = DockerStats.CalculateCpuPercent(stats);
        Assert.Equal(0.0, percent);
    }

    [Fact]
    public void CalculateCpuPercent_WhenTheSystemUsageDidNotGrow_ShouldBeZero()
    {
        var stats = Stats(systemDelta: 0);
        var percent = DockerStats.CalculateCpuPercent(stats);
        Assert.Equal(0.0, percent);
    }

    [Fact]
    public void CountOnlineCpus_ShouldUseTheOnlineCpus()
    {
        IList<ulong> perCpuUsage = [1, 2];
        var cpu = Cpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 4, perCpuUsage: perCpuUsage);
        var count = DockerStats.CountOnlineCpus(cpu);
        Assert.Equal(4u, count);
    }

    [Fact]
    public void CountOnlineCpus_WhenTheOnlineCpusAreMissing_ShouldCountThePerCpuUsage()
    {
        IList<ulong> perCpuUsage = [1, 2, 3];
        var cpu = Cpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0, perCpuUsage: perCpuUsage);
        var count = DockerStats.CountOnlineCpus(cpu);
        Assert.Equal(3u, count);
    }

    [Fact]
    public void CountOnlineCpus_WhenDockerReportsNoCpus_ShouldBeZero()
    {
        var cpu = Cpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0);
        var count = DockerStats.CountOnlineCpus(cpu);
        Assert.Equal(0u, count);
    }

    [Fact]
    public void CalculateCpuPercent_WhenTheOnlineCpusAreMissing_ShouldScaleByThePerCpuUsage()
    {
        var stats = Stats();
        IList<ulong> perCpuUsage = [150, 150];
        stats.CPUStats = Cpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0, perCpuUsage: perCpuUsage);
        var percent = DockerStats.CalculateCpuPercent(stats);
        Assert.Equal(40.0, percent);
    }

    [Fact]
    public void ToMetrics_WhenDockerReportsNoCpus_ShouldSkipThePush()
    {
        var stats = Stats();
        stats.CPUStats = Cpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0);
        var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
        Assert.IsType<Option<DockerMetrics>.None>(converted);
    }

    [Fact]
    public void ToMetrics_ShouldConvertCpuAndMemory()
    {
        var stats = Stats();
        var cpu = CpuPercent.Parse(80.0).OrThrow();
        var memory = MemoryMB.Parse(256.0).OrThrow();
        var metrics = new DockerMetrics
        {
            Timestamp = ReadAt,
            ContainerId = Id,
            ContainerName = RabbitMq,
            CpuPercent = cpu,
            MemoryMB = memory,
        };
        var expected = new Option<DockerMetrics>.Some(metrics);

        var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
        Assert.Equal(expected, converted);
    }

    [Fact]
    public void ToMetrics_ShouldLeaveOutTheInactivePageCache()
    {
        var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 56 * 1024 * 1024 };
        var stats = Stats(memoryBreakdown: breakdown);
        var cpu = CpuPercent.Parse(80.0).OrThrow();
        var memory = MemoryMB.Parse(200.0).OrThrow();
        var metrics = new DockerMetrics
        {
            Timestamp = ReadAt,
            ContainerId = Id,
            ContainerName = RabbitMq,
            CpuPercent = cpu,
            MemoryMB = memory,
        };
        var expected = new Option<DockerMetrics>.Some(metrics);

        var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
        Assert.Equal(expected, converted);
    }

    [Fact]
    public void CalculateMemoryBytes_OnCgroupV2_ShouldSubtractTheInactiveFiles()
    {
        var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 300, ["active_file"] = 50 };
        var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
        Assert.Equal(700.0, bytes);
    }

    [Fact]
    public void CalculateMemoryBytes_OnCgroupV1_ShouldSubtractTheTotalInactiveFiles()
    {
        var breakdown = new Dictionary<string, ulong> { ["total_inactive_file"] = 400, ["inactive_file"] = 300 };
        var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
        Assert.Equal(600.0, bytes);
    }

    [Fact]
    public void CalculateMemoryBytes_WhenTheCacheIsNotBelowTheUsage_ShouldKeepTheUsage()
    {
        var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 1_000 };
        var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
        Assert.Equal(1_000.0, bytes);
    }

    [Fact]
    public void CalculateMemoryBytes_WhenThereIsNoBreakdown_ShouldKeepTheUsage()
    {
        var bytes = DockerStats.CalculateMemoryBytes(1_000, null);
        Assert.Equal(1_000.0, bytes);
    }

    [Fact]
    public void ToMetrics_WhenThereIsNoPreviousReading_ShouldSkipThePush()
    {
        var stats = Stats(previousSystemUsage: 0);
        var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
        Assert.IsType<Option<DockerMetrics>.None>(converted);
    }

    [Fact]
    public void ToMetrics_WhenThereIsNoMemoryUsage_ShouldSkipThePush()
    {
        var stats = Stats();
        stats.MemoryStats = null;
        var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
        Assert.IsType<Option<DockerMetrics>.None>(converted);
    }
}
