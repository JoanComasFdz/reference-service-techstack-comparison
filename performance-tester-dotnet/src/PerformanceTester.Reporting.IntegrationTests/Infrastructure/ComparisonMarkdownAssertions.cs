using JoanComasFdz.AssertingThat;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the Markdown comparison <see cref="ComparisonReportGenerator"/> wrote.
/// </summary>
public static class ComparisonMarkdownAssertions
{
    /// <summary>
    /// Asserts that the comparison has every section and subsection, in the wording the README describes.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> HasEverySection(
        this AssertingThat<ComparisonMarkdown> assertingThat)
    {
        string[] headers =
        [
            "# Baseline Comparison Report",
            "## What This Compares",
            "## Test Environment",
            "## Test Runs Overview (sorted by Runtime - not ranked)",
            "## At a Glance (sorted by service - each value with its place in its own table)",
            "## Throughput Comparison",
            "### Event Processing Throughput (sorted by Avg - higher is better)",
            "### API Throughput (sorted by Avg - higher is better)",
            "## Resource Usage Comparison",
            "### Process CPU Usage (sorted by CPU ms/event - lower is better)",
            "### Process Memory Usage (sorted by Avg - lower is better)",
            "### System-Wide Metrics* (in run order - not ranked)",
            "## Performance Highlights",
        ];

        var markdown = assertingThat.InstanceToAssert.Markdown;
        Assert.All(headers, header => Assert.Contains(header, markdown));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the comparison names each of <paramref name="services"/>.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> Lists(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        params string[] services)
    {
        var markdown = assertingThat.InstanceToAssert.Markdown;
        Assert.All(services, service => Assert.Contains(service, markdown));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the throughput table's footnotes explain Min, Std Dev and CV%.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> ExplainsTheThroughputStatistics(
        this AssertingThat<ComparisonMarkdown> assertingThat)
    {
        string[] footnotes =
        [
            "*Min (events/s): Lowest throughput recorded during testing (excludes zero values). Higher values indicate better worst-case performance.",
            "**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.",
            "***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.",
        ];

        var markdown = assertingThat.InstanceToAssert.Markdown;
        Assert.All(footnotes, footnote => Assert.Contains(footnote, markdown));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that, in the section headed <paramref name="section"/>, each of <paramref name="awards"/> (a value with
    /// its medal, such as <c>90.00 🥇</c>) appears.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> Awards(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        string section,
        params string[] awards)
    {
        var content = assertingThat.InstanceToAssert.Markdown.ExtractSection(section);
        Assert.All(awards, award => Assert.Contains(award, content));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that, in the section headed <paramref name="section"/>, the row of <paramref name="service"/> shows
    /// <paramref name="award"/> (a value with its medal, such as <c>2000.00 🥇</c>).
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> AwardsTo(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        string section,
        string service,
        string award)
    {
        var lines = assertingThat.InstanceToAssert.Markdown.ExtractSection(section).Split('\n');
        var row = lines.First(line => line.Contains(service));
        Assert.Contains(award, row);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that, in the section headed <paramref name="section"/>, <paramref name="award"/> appears exactly
    /// <paramref name="expectedTimes"/> times.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> AwardsTimes(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        string section,
        string award,
        int expectedTimes)
    {
        var content = assertingThat.InstanceToAssert.Markdown.ExtractSection(section);
        var times = content.CountOccurrences(award);
        Assert.Equal(expectedTimes, times);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the table in the section headed <paramref name="section"/> has one row per service of
    /// <paramref name="servicesInOrder"/>, in that order.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> RanksInOrder(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        string section,
        params string[] servicesInOrder)
    {
        var rows = assertingThat.InstanceToAssert.Markdown.ExtractSection(section)
            .Split('\n')
            .Where(line => line.StartsWith("| ") && line.Contains("Service"))
            .ToList();
        Assert.Equal(servicesInOrder.Length, rows.Count);
        for (var rank = 0; rank < servicesInOrder.Length; rank++)
        {
            Assert.Contains(servicesInOrder[rank], rows[rank]);
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the Performance Highlights section has each of <paramref name="highlights"/>.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> Highlights(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        params string[] highlights)
    {
        var content = assertingThat.InstanceToAssert.Markdown.ExtractSection("## Performance Highlights");
        Assert.All(highlights, highlight => Assert.Contains(highlight, content));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the Performance Highlights section doesn't mention <paramref name="text"/>.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> DoesNotHighlight(
        this AssertingThat<ComparisonMarkdown> assertingThat,
        string text)
    {
        var content = assertingThat.InstanceToAssert.Markdown.ExtractSection("## Performance Highlights");
        Assert.DoesNotContain(text, content);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the environment names the .NET version the tester ran on.
    /// </summary>
    public static AssertingThat<ComparisonMarkdown> ShowsTheDotNetVersion(
        this AssertingThat<ComparisonMarkdown> assertingThat)
    {
        var markdown = assertingThat.InstanceToAssert.Markdown;
        Assert.Contains("**.NET Version:**", markdown);
        return assertingThat;
    }
}
