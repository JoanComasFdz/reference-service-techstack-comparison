using System.IO.Compression;
using System.Text.Json;
using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.Reading;
using PerformanceTester.ApiLoadTesting.Summary;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

/// <summary>
/// Reads a real k6 output file, recorded with the tester's read script, and checks the tester's figures against the
/// ones k6 itself printed for the same run (its end-of-test summary, saved next to it) and the request count of the
/// server it ran against. How it was recorded: <c>TestData/README.md</c>.
/// </summary>
public sealed class RecordedK6OutputTests
{
    private const string Output = "TestData/k6-read-2vus-2s.json.gz";

    private const string K6Summary = "TestData/k6-read-2vus-2s.summary.json";

    /// <summary>The requests the server counted while k6 ran: every one it received, each fifth answered 500.</summary>
    private const int RequestsTheServerReceived = 664;

    private static readonly DateTimeOffset ReadAt = new(2026, 12, 22, 21, 3, 0, TimeSpan.Zero);

    private static readonly LoadDuration TwoSeconds = LoadDuration.Parse(TimeSpan.FromSeconds(2)).OrThrow();

    private static readonly ApiLoadTestOutcome Completed = new ApiLoadTestOutcome.Completed();

    private static IEnumerable<string> ReadLines()
    {
        using var file = File.OpenRead(Output);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        while (reader.ReadLine() is { } line)
        {
            yield return line;
        }
    }

    /// <summary>Every line through <see cref="OutputReader.Decide"/>, as the tester reads k6 while it runs.</summary>
    private static (ReadingState State, IReadOnlyList<K6Point> Points) Read()
    {
        var state = ReadingState.StartAt(ReadAt, TwoSeconds);
        var points = new List<K6Point>();
        foreach (var line in ReadLines())
        {
            var step = OutputReader.Decide(state, line, ReadAt);
            state = step.Next;
            var kept = step.Actions.OfType<ReadingAction.KeepPoint>().Select(keep => keep.Point);
            points.AddRange(kept);
        }

        return (state, points);
    }

    /// <summary>The same, with the lines <see cref="K6OutputLines"/> keeps from the file's bytes, as the tester reads k6's output.</summary>
    private static async Task<(ReadingState State, IReadOnlyList<K6Point> Points)> ReadAsBytes()
    {
        await using var file = File.OpenRead(Output);
        await using var gzip = new GZipStream(file, CompressionMode.Decompress);
        var state = ReadingState.StartAt(ReadAt, TwoSeconds);
        var points = new List<K6Point>();
        await foreach (var line in K6OutputLines.ReadAsync(gzip))
        {
            var step = OutputReader.Decide(state, line, ReadAt);
            state = step.Next;
            var kept = step.Actions.OfType<ReadingAction.KeepPoint>().Select(keep => keep.Point);
            points.AddRange(kept);
        }

        return (state, points);
    }

    private static ApiLoadTestResult Summarize()
    {
        var (_, points) = Read();
        return LoadTestSummary.Summarize(points, ReadAt, TwoSeconds.Value, Completed);
    }

    private static JsonElement ReadK6Metric(string name)
    {
        var text = File.ReadAllText(K6Summary);
        using var summary = JsonDocument.Parse(text);
        return summary.RootElement.GetProperty("metrics").GetProperty(name).Clone();
    }

    private static double ReadSuccessfulDuration(string statistic) =>
        ReadK6Metric("http_req_duration{expected_response:true}").GetProperty(statistic).GetDouble();

    [Fact]
    public void EveryLineRead_CountsEveryRequestTheServerReceived()
    {
        var k6Requests = ReadK6Metric("http_reqs").GetProperty("count").GetInt32();

        var (state, _) = Read();
        Assert.Equal(RequestsTheServerReceived, k6Requests);
        Assert.Equal(RequestsTheServerReceived, state.Requests.Value);
    }

    [Fact]
    public void EveryLineRead_CountsTheFailedRequestsK6Counted()
    {
        // http_req_failed: "passes" are the failed requests.
        var k6Failed = ReadK6Metric("http_req_failed").GetProperty("passes").GetInt32();

        var (state, _) = Read();
        Assert.Equal(RequestsTheServerReceived / 5, k6Failed);
        Assert.Equal(k6Failed, state.Failed.Value);
    }

    [Fact]
    public async Task LinesKeptFromTheBytes_AreTheLinesKeptWhenReadOneByOne()
    {
        var (expectedState, expectedPoints) = Read();

        var (state, points) = await ReadAsBytes();
        Assert.Equal(expectedState, state);
        Assert.Equal(expectedPoints, points);
    }

    [Fact]
    public void EveryLineRead_LeavesNoLineUnreadable()
    {
        var (state, _) = Read();
        Assert.Equal(LineCount.Zero, state.Unreadable);
    }

    [Fact]
    public void Summary_CountsWhatTheReaderCounted()
    {
        var (state, _) = Read();

        var result = Summarize();
        Assert.Equal(state.Requests, result.TotalRequests);
        Assert.Equal(state.Failed, result.FailedRequests);
    }

    [Fact]
    public void Summary_AveragesTheSuccessfulResponseTimesAsK6Did()
    {
        var k6Average = ReadSuccessfulDuration("avg");

        var result = Summarize();
        // The tester rounds to two decimals.
        Assert.Equal(k6Average, result.AverageRequestDurationMs.Value, tolerance: 0.005);
    }

    [Theory]
    [InlineData("p(95)")]
    [InlineData("p(99)")]
    public void Summary_FindsThePercentilesK6Found(string percentile)
    {
        // k6 interpolates between the two response times around the rank; the tester takes the one at it (nearest
        // rank). Here the two never differ by more than 0.1 ms.
        var k6Value = ReadSuccessfulDuration(percentile);

        var result = Summarize();
        var tester = percentile == "p(95)" ? result.P95RequestDurationMs : result.P99RequestDurationMs;
        Assert.Equal(k6Value, tester.Value, tolerance: 0.1);
    }

    [Fact]
    public void Summary_RatesTheSuccessfulRequestsOverTheRun()
    {
        // k6 rates every request over its whole run, start-up included; the tester rates the successful ones from the
        // first request to the last. Both are about 2 s here, so the rates agree once k6's is cut to the successful share.
        var k6Rate = ReadK6Metric("http_reqs").GetProperty("rate").GetDouble();
        var successfulShare = (double)(RequestsTheServerReceived - (RequestsTheServerReceived / 5)) / RequestsTheServerReceived;
        var expected = k6Rate * successfulShare;

        var result = Summarize();
        Assert.Equal(expected, result.RequestsPerSecond.Value, tolerance: expected * 0.02);
    }
}
