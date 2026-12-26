using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>A file the CLI writes in its results folder, by what ends its name.</summary>
[Union]
public partial record ReportFile
{
    /// <summary>The run's report, samples included.</summary>
    public partial record Report;

    public partial record Chart;

    /// <summary>What <c>compare</c> writes.</summary>
    public partial record ComparisonSummary;

    public partial record Unlisted(string Shown);

    /// <summary>The only place the files' name endings live. A test run's report ends in the service's name.</summary>
    public string ToShownText() => Match(
        report => ".json",
        chart => ".chart.png",
        comparisonSummary => "-summary.md",
        unlisted => unlisted.Shown);

    /// <summary>Every file one test run writes.</summary>
    public static IReadOnlyList<ReportFile> OfATestRun { get; } =
    [new Report(), new Chart()];

    /// <summary>
    /// The file named <paramref name="fileName"/>; derived from <see cref="ToShownText"/>, the longest ending first.
    /// </summary>
    public static ReportFile Read(string fileName)
    {
        var comparisonSummary = new ComparisonSummary();
        var unlisted = new Unlisted(fileName);
        return OfATestRun.Append(comparisonSummary)
            .OrderByDescending(file => file.ToShownText().Length)
            .Where(file => fileName.EndsWith(file.ToShownText(), StringComparison.Ordinal))
            .DefaultIfEmpty(unlisted)
            .First();
    }
}
