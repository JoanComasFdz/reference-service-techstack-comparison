namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

public sealed record ContainerMetricsSnapshot(IReadOnlyList<MonitoredContainer> Containers);
