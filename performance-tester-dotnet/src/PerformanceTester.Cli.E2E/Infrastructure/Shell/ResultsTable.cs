using System.Globalization;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Test Results ===": the throughput of each phase and how the API calls went.</summary>
public sealed class ResultsTable
{
    private readonly Func<CliRun> _run;

    internal ResultsTable(Func<CliRun> run) => _run = run;

    public Task<ResultsTableSnapshot> ReadAsync()
    {
        var rows = OutputLines.Table(_run().Lines, "Test Results").ToDictionary(row => row.Label, row => row.Value);
        return Task.FromResult(new ResultsTableSnapshot(
            Shown: rows,
            PublishThroughput: Number(rows, "Publish Throughput"),
            ConsumeThroughput: Number(rows, "Consume Throughput"),
            ApiThroughput: Number(rows, "API Throughput"),
            SuccessRate: Number(rows, "Success Rate")));
    }

    // "871.1 events/sec", "1,177.8 req/sec", "100.0%": the number the row starts with.
    private static double? Number(IReadOnlyDictionary<string, string> rows, string label) =>
        rows.TryGetValue(label, out var shown)
        && double.TryParse(
            new string(shown.TakeWhile(c => char.IsDigit(c) || c is '.' or ',').ToArray()),
            NumberStyles.Number,
            CultureInfo.InvariantCulture,
            out var number)
            ? number
            : null;
}

/// <summary>The results as shown: every row's text, and the numbers a scenario checks.</summary>
public sealed record ResultsTableSnapshot(
    IReadOnlyDictionary<string, string> Shown,
    double? PublishThroughput,
    double? ConsumeThroughput,
    double? ApiThroughput,
    double? SuccessRate);
