namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// The PNG file <see cref="ChartGenerator"/> drew, as the object its assertions extend.
/// </summary>
/// <param name="Path">The file's path.</param>
public sealed record ChartPng(string Path);
