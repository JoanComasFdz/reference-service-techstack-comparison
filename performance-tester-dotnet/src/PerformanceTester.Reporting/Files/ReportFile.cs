namespace PerformanceTester.Reporting.Files;

/// <summary>
/// One file of a test's report: its name in the results folder, and its JSON.
/// </summary>
internal sealed record ReportFile(string Name, string Json);
