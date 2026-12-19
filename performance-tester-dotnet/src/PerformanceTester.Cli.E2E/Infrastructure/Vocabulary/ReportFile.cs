using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>A file the CLI writes in its results folder, by what ends its name.</summary>
[Union]
public partial record ReportFile
{
    public partial record Summary;

    public partial record ResourceMetrics;

    public partial record EventsThroughput;

    public partial record ApiThroughput;

    public partial record WriteApiThroughput;

    public partial record PostgresMetrics;

    public partial record RabbitMqMetrics;

    public partial record SystemMetrics;

    public partial record Chart;

    /// <summary>What <c>compare</c> writes.</summary>
    public partial record ComparisonSummary;

    public partial record Unlisted(string Shown);

    /// <summary>The only place the files' name endings live. A test run's summary ends in the service's name.</summary>
    public string ToShownText() => Match(
        summary => ".json",
        resourceMetrics => ".resource-metrics.json",
        eventsThroughput => ".events-throughput.json",
        apiThroughput => ".api-throughput.json",
        writeApiThroughput => ".write-api-throughput.json",
        postgresMetrics => ".postgres-metrics.json",
        rabbitMqMetrics => ".rabbitmq-metrics.json",
        systemMetrics => ".system-metrics.json",
        chart => ".chart.png",
        comparisonSummary => "-summary.md",
        unlisted => unlisted.Shown);

    /// <summary>Every file one test run writes.</summary>
    public static IReadOnlyList<ReportFile> OfATestRun { get; } =
    [
        new Summary(), new ResourceMetrics(), new EventsThroughput(), new ApiThroughput(), new WriteApiThroughput(),
        new PostgresMetrics(), new RabbitMqMetrics(), new SystemMetrics(), new Chart()
    ];

    /// <summary>
    /// The file named <paramref name="fileName"/>; derived from <see cref="ToShownText"/>, the longest ending first
    /// (every metrics file also ends in ".json").
    /// </summary>
    public static ReportFile Read(string fileName)
    {
        var comparisonSummary = new ComparisonSummary();
        return OfATestRun.Append(comparisonSummary)
                   .OrderByDescending(file => file.ToShownText().Length)
                   .FirstOrDefault(file => fileName.EndsWith(file.ToShownText(), StringComparison.Ordinal))
               ?? new Unlisted(fileName);
    }
}
