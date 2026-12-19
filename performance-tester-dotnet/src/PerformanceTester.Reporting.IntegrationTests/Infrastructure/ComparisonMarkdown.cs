namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// The Markdown comparison <see cref="ComparisonReportGenerator"/> wrote, as the object its assertions extend.
/// </summary>
/// <param name="Markdown">The file's content.</param>
public sealed record ComparisonMarkdown(string Markdown);
