namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// The JSON files <see cref="ReportGenerator"/> wrote for a run, as the object their assertions extend.
/// </summary>
/// <param name="Directory">The folder they were written to.</param>
public sealed record ReportFiles(string Directory);
