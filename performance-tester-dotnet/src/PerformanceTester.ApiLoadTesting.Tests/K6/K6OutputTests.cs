using System.Text;
using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

public sealed class K6OutputTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 17, 19, 25, 29, 442, TimeSpan.Zero);

    private static string FormatPoint(string metric, string value, string expectedResponse = "true")
    {
        return $$$$"""{"metric":"{{{{metric}}}}","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":{{{{value}}}},"tags":{"expected_response":"{{{{expectedResponse}}}}"}}}""";
    }

    private static ParseLineError BuildSkipped(string line)
    {
        var parsed = K6Output.ParseLine(line);
        var failure = Assert.IsType<Result<K6Point, ParseLineError>.Failure>(parsed);
        return failure.Error;
    }

    // object: K6Point is internal, and a public test method can't take it as a parameter.
    public static TheoryData<string, string, string, object> Points => new()
    {
        { "http_reqs", "1", "true", new K6Point.RequestMade(Time, Succeeded: true) },
        { "http_reqs", "1", "false", new K6Point.RequestMade(Time, Succeeded: false) },
        { "http_req_duration", "1.25", "true", new K6Point.RequestTimed(Time, 1.25, Succeeded: true) },
        { "http_req_duration", "1.25", "false", new K6Point.RequestTimed(Time, 1.25, Succeeded: false) },
        { "vus", "3", "true", new K6Point.VirtualUsersSampled(Time, 3) },
    };

    public sealed class ParseLine
    {
        [Theory]
        [MemberData(nameof(Points), MemberType = typeof(K6OutputTests))]
        public void APointOfAMetricInUse_ReadsIt(string metric, string value, string expectedResponse, object expected)
        {
            var line = FormatPoint(metric, value, expectedResponse);
            var parsed = K6Output.ParseLine(line);
            var success = Assert.IsType<Result<K6Point, ParseLineError>.Success>(parsed);
            Assert.Equal(expected, success.Value);
        }

        [Fact]
        public void TheTimeHasNanoseconds_ReadsItToTheTick()
        {
            // k6 writes nanoseconds; DateTimeOffset keeps 100 ns ticks.
            const string line = """{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.4420414Z","value":1,"tags":{"expected_response":"true"}}}""";
            var time = Time.AddTicks(414);
            var expected = new K6Point.RequestMade(time, Succeeded: true);

            var parsed = K6Output.ParseLine(line);
            var success = Assert.IsType<Result<K6Point, ParseLineError>.Success>(parsed);
            Assert.Equal(expected, success.Value);
        }

        [Theory]
        [InlineData("""{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1}}""")]
        [InlineData("""{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1,"tags":null}}""")]
        [InlineData("""{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":1,"tags":{"status":"200"}}}""")]
        public void ARequestHasNoExpectedResponseTag_DoesNotCountItAsASuccess(string line)
        {
            var expected = new K6Point.RequestMade(Time, Succeeded: false);

            var parsed = K6Output.ParseLine(line);
            var success = Assert.IsType<Result<K6Point, ParseLineError>.Success>(parsed);
            Assert.Equal(expected, success.Value);
        }

        [Fact]
        public void HttpReqFailed_SkipsIt()
        {
            // The expected_response tag on http_reqs already says whether the request failed.
            var line = FormatPoint("http_req_failed", "1", "false");
            var expected = new ParseLineError.IrrelevantMetric("http_req_failed");

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Fact]
        public void AMetricNotInUse_SkipsIt()
        {
            var line = FormatPoint("http_req_waiting", "0.5");
            var expected = new ParseLineError.IrrelevantMetric("http_req_waiting");

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Fact]
        public void AMetricNotInUse_SkipsItByItsNameWithoutReadingTheRest()
        {
            // Cut short: reading the JSON would find it invalid.
            const string line = """{"metric":"http_req_blocked","type":"Point","data":{"ti""";
            var expected = new ParseLineError.IrrelevantMetric("http_req_blocked");

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Fact]
        public void AMetricDefinition_SkipsIt()
        {
            const string line = """{"type":"Metric","data":{"name":"http_reqs","type":"counter"},"metric":"http_reqs"}""";
            var expected = new ParseLineError.NotAPoint("Metric");

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_SkipsIt(string line)
        {
            var error = BuildSkipped(line);
            Assert.IsType<ParseLineError.EmptyLine>(error);
        }

        [Fact]
        public void NotJson_SkipsIt()
        {
            const string line = "running (00m01.0s), 1/1 VUs";
            var expected = new ParseLineError.InvalidJson(line);

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Theory]
        [InlineData("""{"metric":"vus","type":"Point"}""")]
        [InlineData("""{"metric":"vus","type":"Point","data":{"value":1}}""")]
        [InlineData("""{"metric":"vus","type":"Point","data":{"time":"yesterday","value":1}}""")]
        [InlineData("""{"metric":"vus","type":"Point","data":{"time":"2026-12-17T19:25:29Z","value":"1"}}""")]
        public void APointHasNoTimeOrNoNumber_SkipsIt(string line)
        {
            var expected = new ParseLineError.MalformedPoint(line);

            var error = BuildSkipped(line);
            Assert.Equal(expected, error);
        }

        [Fact]
        public void JsonButNotAnObject_SkipsIt()
        {
            var expected = new ParseLineError.NotAPoint(string.Empty);

            var error = BuildSkipped("[1, 2]");
            Assert.Equal(expected, error);
        }
    }

    public sealed class IsUnusedPoint
    {
        [Theory]
        [InlineData("http_req_waiting", true)]
        [InlineData("http_req_failed", true)]
        [InlineData("checks", true)]
        [InlineData("http_reqs", false)]
        [InlineData("http_req_duration", false)]
        [InlineData("vus", false)]
        public void APointLine_IsJudgedByItsMetricsName(string metric, bool unused)
        {
            var line = FormatPoint(metric, "1");
            var bytes = Encoding.UTF8.GetBytes(line);
            var isUnused = K6Output.IsUnusedPoint(bytes);
            Assert.Equal(unused, isUnused);
        }

        [Theory]
        [InlineData("""{"type":"Metric","data":{"name":"http_req_waiting"},"metric":"http_req_waiting"}""")]
        [InlineData("not json")]
        [InlineData("""{"metric":"http_req_waiting""")]
        [InlineData("")]
        public void TheLineDoesntStartLikeAPoint_LeavesItToParseLine(string line)
        {
            var bytes = Encoding.UTF8.GetBytes(line);
            var isUnused = K6Output.IsUnusedPoint(bytes);
            Assert.False(isUnused);
        }
    }
}
