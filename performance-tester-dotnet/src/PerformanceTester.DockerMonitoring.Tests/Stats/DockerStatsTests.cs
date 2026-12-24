using Docker.DotNet.Models;
using PerformanceTester.DockerMonitoring.Stats;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Tests.Stats;

public sealed class DockerStatsTests
{
    private static readonly ContainerId Id = ContainerId.Parse("abc123").OrThrow();

    private static readonly ContainerName RabbitMq = ContainerName.Parse("performance-tester-rabbitmq").OrThrow();

    private static readonly DateTime ReadAt = new(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);

    private static CPUStats BuildCpu(ulong totalUsage, ulong systemUsage, uint onlineCpus, IList<ulong>? perCpuUsage = null)
    {
        var usage = new CPUUsage { TotalUsage = totalUsage, PercpuUsage = perCpuUsage };
        return new CPUStats { CPUUsage = usage, SystemUsage = systemUsage, OnlineCPUs = onlineCpus };
    }

    // By default: 200 of 1,000 system ticks on 4 CPUs = 80%. Memory: 256 MiB, with no breakdown.
    private static ContainerStatsResponse BuildStats(
        ulong cpuDelta = 200,
        ulong systemDelta = 1_000,
        ulong previousSystemUsage = 1_000,
        IDictionary<string, ulong>? memoryBreakdown = null)
    {
        var current = BuildCpu(totalUsage: 100 + cpuDelta, systemUsage: previousSystemUsage + systemDelta, onlineCpus: 4);
        var previous = BuildCpu(totalUsage: 100, systemUsage: previousSystemUsage, onlineCpus: 4);
        var memory = new MemoryStats { Usage = 256 * 1024 * 1024, Stats = memoryBreakdown };
        return new ContainerStatsResponse
        {
            ID = "abc123",
            CPUStats = current,
            PreCPUStats = previous,
            MemoryStats = memory,
        };
    }

    public sealed class CalculateCpuPercent
    {
        [Fact]
        public void BothUsagesGrew_ScalesTheCpuShareByTheOnlineCpus()
        {
            var stats = BuildStats();
            var percent = DockerStats.CalculateCpuPercent(stats);
            Assert.Equal(80.0, percent);
        }

        [Fact]
        public void TheCpuUsageDidNotGrow_IsZero()
        {
            var stats = BuildStats(cpuDelta: 0);
            var percent = DockerStats.CalculateCpuPercent(stats);
            Assert.Equal(0.0, percent);
        }

        [Fact]
        public void TheSystemUsageDidNotGrow_IsZero()
        {
            var stats = BuildStats(systemDelta: 0);
            var percent = DockerStats.CalculateCpuPercent(stats);
            Assert.Equal(0.0, percent);
        }

        [Fact]
        public void TheOnlineCpusAreMissing_ScalesByThePerCpuUsage()
        {
            var stats = BuildStats();
            IList<ulong> perCpuUsage = [150, 150];
            stats.CPUStats = BuildCpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0, perCpuUsage: perCpuUsage);
            var percent = DockerStats.CalculateCpuPercent(stats);
            Assert.Equal(40.0, percent);
        }
    }

    public sealed class CountOnlineCpus
    {
        [Fact]
        public void TheOnlineCpusAreGiven_UsesThem()
        {
            IList<ulong> perCpuUsage = [1, 2];
            var cpu = BuildCpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 4, perCpuUsage: perCpuUsage);
            var count = DockerStats.CountOnlineCpus(cpu);
            Assert.Equal(4u, count);
        }

        [Fact]
        public void TheOnlineCpusAreMissing_CountsThePerCpuUsage()
        {
            IList<ulong> perCpuUsage = [1, 2, 3];
            var cpu = BuildCpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0, perCpuUsage: perCpuUsage);
            var count = DockerStats.CountOnlineCpus(cpu);
            Assert.Equal(3u, count);
        }

        [Fact]
        public void DockerReportsNoCpus_IsZero()
        {
            var cpu = BuildCpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0);
            var count = DockerStats.CountOnlineCpus(cpu);
            Assert.Equal(0u, count);
        }
    }

    public sealed class ToMetrics
    {
        [Fact]
        public void DockerReportsNoCpus_SkipsThePush()
        {
            var stats = BuildStats();
            stats.CPUStats = BuildCpu(totalUsage: 300, systemUsage: 2_000, onlineCpus: 0);
            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            Assert.IsType<Option<DockerMetrics>.None>(converted);
        }

        [Fact]
        public void TwoReadings_ConvertsCpuAndMemory()
        {
            var stats = BuildStats();
            var cpu = CpuPercent.Parse(80.0).OrThrow();
            var memory = MemoryMB.Parse(256.0).OrThrow();
            var metrics = new DockerMetrics(ReadAt, Id, RabbitMq, cpu, memory);
            var expected = new Option<DockerMetrics>.Some(metrics);

            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            Assert.Equal(expected, converted);
        }

        [Fact]
        public void AnInactivePageCache_IsLeftOut()
        {
            var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 56 * 1024 * 1024 };
            var stats = BuildStats(memoryBreakdown: breakdown);
            var cpu = CpuPercent.Parse(80.0).OrThrow();
            var memory = MemoryMB.Parse(200.0).OrThrow();
            var metrics = new DockerMetrics(ReadAt, Id, RabbitMq, cpu, memory);
            var expected = new Option<DockerMetrics>.Some(metrics);

            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            Assert.Equal(expected, converted);
        }

        [Fact]
        public void ThereIsNoPreviousReading_SkipsThePush()
        {
            var stats = BuildStats(previousSystemUsage: 0);
            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            Assert.IsType<Option<DockerMetrics>.None>(converted);
        }

        [Fact]
        public void ThereIsNoMemoryUsage_SkipsThePush()
        {
            var stats = BuildStats();
            stats.MemoryStats = null;
            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            Assert.IsType<Option<DockerMetrics>.None>(converted);
        }

        [Fact]
        public void DockersReadTime_IsTheTimestamp()
        {
            var stats = BuildStats();
            var dockerRead = ReadAt.AddMilliseconds(-250);
            stats.Read = dockerRead;
            var converted = DockerStats.ToMetrics(stats, Id, RabbitMq, ReadAt);
            var metrics = Assert.IsType<Option<DockerMetrics>.Some>(converted).Value;
            Assert.Equal(dockerRead, metrics.Timestamp);
        }
    }

    public sealed class CalculateMemoryBytes
    {
        [Fact]
        public void CgroupV2_SubtractsTheInactiveFiles()
        {
            var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 300, ["active_file"] = 50 };
            var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
            Assert.Equal(700.0, bytes);
        }

        [Fact]
        public void CgroupV1_SubtractsTheTotalInactiveFiles()
        {
            var breakdown = new Dictionary<string, ulong> { ["total_inactive_file"] = 400, ["inactive_file"] = 300 };
            var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
            Assert.Equal(600.0, bytes);
        }

        [Fact]
        public void TheCacheIsNotBelowTheUsage_KeepsTheUsage()
        {
            var breakdown = new Dictionary<string, ulong> { ["inactive_file"] = 1_000 };
            var bytes = DockerStats.CalculateMemoryBytes(1_000, breakdown);
            Assert.Equal(1_000.0, bytes);
        }

        [Fact]
        public void ThereIsNoBreakdown_KeepsTheUsage()
        {
            var bytes = DockerStats.CalculateMemoryBytes(1_000, null);
            Assert.Equal(1_000.0, bytes);
        }
    }

    public sealed class ReadSampledAt
    {
        [Fact]
        public void DockerLeavesOutTheReadTime_UsesTheReceivedTime()
        {
            var stats = BuildStats();
            var sampledAt = DockerStats.ReadSampledAt(stats, ReadAt);
            Assert.Equal(ReadAt, sampledAt);
        }

        [Fact]
        public void TheReadTimeHasNoKind_TakesItAsUtc()
        {
            var stats = BuildStats();
            stats.Read = new DateTime(2026, 12, 16, 23, 59, 59, DateTimeKind.Unspecified);
            var sampledAt = DockerStats.ReadSampledAt(stats, ReadAt);
            var expected = new DateTime(2026, 12, 16, 23, 59, 59, DateTimeKind.Utc);
            Assert.Equal(expected, sampledAt);
            Assert.Equal(DateTimeKind.Utc, sampledAt.Kind);
        }

        [Fact]
        public void TheReadTimeIsLocal_ConvertsItToUtc()
        {
            var stats = BuildStats();
            var utc = new DateTime(2026, 12, 16, 23, 59, 59, DateTimeKind.Utc);
            stats.Read = utc.ToLocalTime();
            var sampledAt = DockerStats.ReadSampledAt(stats, ReadAt);
            Assert.Equal(utc, sampledAt);
            Assert.Equal(DateTimeKind.Utc, sampledAt.Kind);
        }
    }
}
