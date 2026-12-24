using System.Globalization;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Test Results ===": the throughput of each phase and how the API calls went.</summary>
public sealed class ResultsTable
{
    private readonly Func<CliRun> _run;

    internal ResultsTable(Func<CliRun> run) => _run = run;

    public Task<ResultsTableSnapshot> ReadAsync()
    {
        var lines = _run().Lines;
        var rows = OutputLines.ReadTable(lines, "Test Results").ToDictionary(row => row.Label, row => row.Value);
        var publishThroughput = ReadNumber(rows, "Publish Throughput");
        var consumeThroughput = ReadNumber(rows, "Consume Throughput");
        var apiThroughput = ReadNumber(rows, "API Throughput");
        var successRate = ReadNumber(rows, "Success Rate");
        var snapshot = new ResultsTableSnapshot(
            Shown: rows,
            PublishThroughput: publishThroughput,
            ConsumeThroughput: consumeThroughput,
            ApiThroughput: apiThroughput,
            SuccessRate: successRate);
        return Task.FromResult(snapshot);
    }

    // "871.1 events/sec", "1,177.8 req/sec", "100.0%": the number the row starts with.
    private static double? ReadNumber(IReadOnlyDictionary<string, string> rows, string label)
    {
        if (!rows.TryGetValue(label, out var shown))
        {
            return null;
        }

        var digits = shown.TakeWhile(c => char.IsDigit(c) || c is '.' or ',').ToArray();
        var start = new string(digits);
        return double.TryParse(start, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
    }
}
