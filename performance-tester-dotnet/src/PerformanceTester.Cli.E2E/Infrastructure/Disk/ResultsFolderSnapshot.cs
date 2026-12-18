namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

/// <summary>The files as named on disk, and as the kind of report each is.</summary>
public sealed record ResultsFolderSnapshot(IReadOnlyList<string> FileNames, IReadOnlyList<ReportFile> Files);
