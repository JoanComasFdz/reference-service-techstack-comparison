namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

/// <summary>A container as a metrics report names it: its name, its Docker id, how many samples it has.</summary>
public sealed record MonitoredContainer(Container Container, string Id, int Samples);
