using System.Text;

using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

public sealed class K6OutputLinesTests
{
    private const string Request = """{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1,"tags":{"expected_response":"true"}}}""";

    private const string Duration = """{"metric":"http_req_duration","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1.25,"tags":{"expected_response":"true"}}}""";

    private const string Waiting = """{"metric":"http_req_waiting","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1.1,"tags":{"expected_response":"true"}}}""";

    private const string Definition = """{"type":"Metric","data":{"name":"http_reqs","type":"counter","contains":"default","thresholds":[],"submetrics":null},"metric":"http_reqs"}""";

    private static async Task<List<string>> Read(Stream output)
    {
        var lines = new List<string>();
        await foreach (var line in K6OutputLines.ReadAsync(output))
        {
            lines.Add(line);
        }

        return lines;
    }

    private static MemoryStream ToStream(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return new MemoryStream(bytes);
    }

    /// <summary>Gives at most <c>pieceSize</c> bytes per read, as a pipe does when k6 has written only part of a line.</summary>
    private sealed class TricklingStream(byte[] bytes, int pieceSize) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var piece = buffer[..Math.Min(pieceSize, buffer.Length)];
            return base.ReadAsync(piece, cancellationToken);
        }
    }

    public sealed class ReadAsync
    {
        [Fact]
        public async Task PointsOfUsedAndUnusedMetrics_DropsOnlyTheUnused()
        {
            var text = $"{Waiting}\n{Request}\n{Definition}\n\nnot json\n{Duration}\n{Waiting}\n";
            string[] expected = [Request, Definition, string.Empty, "not json", Duration];

            using var output = ToStream(text);
            var lines = await Read(output);
            Assert.Equal(expected, lines);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(7)]
        [InlineData(100)]
        public async Task TheOutputArrivesInPieces_JoinsTheLines(int pieceSize)
        {
            var text = $"{Request}\n{Waiting}\n{Duration}\n";
            var bytes = Encoding.UTF8.GetBytes(text);
            string[] expected = [Request, Duration];

            using var output = new TricklingStream(bytes, pieceSize);
            var lines = await Read(output);
            Assert.Equal(expected, lines);
        }

        [Fact]
        public async Task ALineIsLongerThanTheBuffer_ReadsItWhole()
        {
            var longLine = new string('x', 300_000);
            var text = $"{longLine}\n{Request}\n";
            string[] expected = [longLine, Request];

            using var output = ToStream(text);
            var lines = await Read(output);
            Assert.Equal(expected, lines);
        }

        [Fact]
        public async Task LinesEndInCarriageReturns_DropsThem()
        {
            var text = $"{Request}\r\n{Waiting}\r\n{Duration}\r\n";
            string[] expected = [Request, Duration];

            using var output = ToStream(text);
            var lines = await Read(output);
            Assert.Equal(expected, lines);
        }

        [Theory]
        [InlineData(Request, true)]
        [InlineData(Waiting, false)]
        public async Task TheLastLineHasNoLineEnd_ReadsItUnlessUnused(string last, bool kept)
        {
            var text = $"{Duration}\n{last}";
            string[] expected = kept ? [Duration, last] : [Duration];

            using var output = ToStream(text);
            var lines = await Read(output);
            Assert.Equal(expected, lines);
        }

        [Fact]
        public async Task TheOutputIsEmpty_GivesNoLines()
        {
            using var output = ToStream(string.Empty);
            var lines = await Read(output);
            Assert.Empty(lines);
        }
    }
}
