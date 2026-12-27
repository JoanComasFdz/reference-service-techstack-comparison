using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Test Results ===": the throughput of each phase and how the API calls went.</summary>
public sealed class ResultsTable
{
    private readonly PerformanceTesterCli _cli;

    internal ResultsTable(PerformanceTesterCli cli) => _cli = cli;

    public ResultsTableSnapshot Read()
    {
        var lines = _cli.ReadFinishedRun().Lines;
        var rows = OutputLines.ReadTable(lines, "Test Results").ToDictionary(row => row.Label, row => row.Value);
        var publishThroughput = ReadNumber(rows, "Publish Throughput");
        var consumeThroughput = ReadNumber(rows, "Consume Throughput");
        var apiThroughput = ReadNumber(rows, "API Throughput");
        var totalRequests = ReadNumber(rows, "Total Requests");
        var successRate = ReadNumber(rows, "Success Rate");
        var writeThroughput = ReadNumber(rows, "Write Throughput");
        var writeRequests = ReadNumber(rows, "Write Requests");
        var writeSuccessRate = ReadNumber(rows, "Write Success Rate");
        var snapshot = new ResultsTableSnapshot(
            Shown: rows,
            PublishThroughput: publishThroughput,
            ConsumeThroughput: consumeThroughput,
            ApiThroughput: apiThroughput,
            TotalRequests: totalRequests,
            SuccessRate: successRate,
            WriteThroughput: writeThroughput,
            WriteRequests: writeRequests,
            WriteSuccessRate: writeSuccessRate);
        return snapshot;
    }

    // "871.1 events/sec", "1,177.8 req/sec", "1,204", "100.0%": the number the row starts with ("-" has none).
    private static PerformanceTester.Functional.Option<double> ReadNumber(IReadOnlyDictionary<string, string> rows, string label)
    {
        if (!rows.TryGetValue(label, out var shown))
        {
            return new PerformanceTester.Functional.Option<double>.None();
        }

        var digits = shown.TakeWhile(c => char.IsDigit(c) || c is '.' or ',').ToArray();
        var start = new string(digits);
        return double.TryParse(start, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? new PerformanceTester.Functional.Option<double>.Some(number)
            : new PerformanceTester.Functional.Option<double>.None();
    }
}
