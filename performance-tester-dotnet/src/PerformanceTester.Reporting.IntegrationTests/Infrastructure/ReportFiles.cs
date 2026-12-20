namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// The JSON file <see cref="ReportGenerator"/> wrote for a run, as the object their assertions extend.
/// </summary>
/// <param name="Directory">The folder it was written to.</param>
public sealed record ReportFiles(string Directory);
