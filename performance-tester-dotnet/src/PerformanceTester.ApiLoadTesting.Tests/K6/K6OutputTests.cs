using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

public sealed class K6OutputTests
{
    private static readonly DateTimeOffset Time = new(2026, 12, 17, 19, 25, 29, 442, TimeSpan.Zero);

    private static string Point(string metric, string value) =>
        $$$$"""{"metric":"{{{{metric}}}}","type":"Point","data":{"time":"2026-12-17T19:25:29.442Z","value":{{{{value}}}},"tags":{"status":"200"}}}""";

    private static ParseLineError Skipped(string line)
    {
        var parsed = K6Output.ParseLine(line);
        var failure = Assert.IsType<Result<K6Point, ParseLineError>.Failure>(parsed);
        return failure.Error;
    }

    // object: K6Point is internal, and a public test method can't take it as a parameter.
    public static TheoryData<string, string, object> Points => new()
    {
        { "http_reqs", "1", new K6Point.RequestMade(Time) },
        { "http_req_duration", "1.25", new K6Point.RequestTimed(Time, 1.25) },
        { "http_req_failed", "1", new K6Point.RequestChecked(Time, true) },
        { "http_req_failed", "0", new K6Point.RequestChecked(Time, false) },
        { "vus", "3", new K6Point.VirtualUsersSampled(Time, 3) },
    };

    [Theory]
    [MemberData(nameof(Points))]
    public void ParseLine_WhenAPointOfAMetricInUse_ShouldReadIt(string metric, string value, object expected)
    {
        var line = Point(metric, value);
        var parsed = K6Output.ParseLine(line);
        var success = Assert.IsType<Result<K6Point, ParseLineError>.Success>(parsed);
        Assert.Equal(expected, success.Value);
    }

    [Fact]
    public void ParseLine_WhenTheTimeHasNanoseconds_ShouldReadItToTheTick()
    {
        // k6 writes nanoseconds; DateTimeOffset keeps 100 ns ticks.
        const string line = """{"metric":"http_reqs","type":"Point","data":{"time":"2026-12-17T19:25:29.4420414Z","value":1}}""";
        var time = Time.AddTicks(414);
        var expected = new K6Point.RequestMade(time);

        var parsed = K6Output.ParseLine(line);
        var success = Assert.IsType<Result<K6Point, ParseLineError>.Success>(parsed);
        Assert.Equal(expected, success.Value);
    }

    [Fact]
    public void ParseLine_WhenAMetricNotInUse_ShouldSkipIt()
    {
        var line = Point("http_req_waiting", "0.5");
        var expected = new ParseLineError.IrrelevantMetric("http_req_waiting");

        var error = Skipped(line);
        Assert.Equal(expected, error);
    }

    [Fact]
    public void ParseLine_WhenAMetricNotInUse_ShouldSkipItByItsNameWithoutReadingTheRest()
    {
        // Cut short: reading the JSON would find it invalid.
        const string line = """{"metric":"http_req_blocked","type":"Point","data":{"ti""";
        var expected = new ParseLineError.IrrelevantMetric("http_req_blocked");

        var error = Skipped(line);
        Assert.Equal(expected, error);
    }

    [Fact]
    public void ParseLine_WhenAMetricDefinition_ShouldSkipIt()
    {
        const string line = """{"type":"Metric","data":{"name":"http_reqs","type":"counter"},"metric":"http_reqs"}""";
        var expected = new ParseLineError.NotAPoint("Metric");

        var error = Skipped(line);
        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ParseLine_WhenEmpty_ShouldSkipIt(string line)
    {
        var error = Skipped(line);
        Assert.IsType<ParseLineError.EmptyLine>(error);
    }

    [Fact]
    public void ParseLine_WhenNotJson_ShouldSkipIt()
    {
        const string line = "running (00m01.0s), 1/1 VUs";
        var expected = new ParseLineError.InvalidJson(line);

        var error = Skipped(line);
        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("""{"metric":"vus","type":"Point"}""")]
    [InlineData("""{"metric":"vus","type":"Point","data":{"value":1}}""")]
    [InlineData("""{"metric":"vus","type":"Point","data":{"time":"yesterday","value":1}}""")]
    [InlineData("""{"metric":"vus","type":"Point","data":{"time":"2026-12-17T19:25:29Z","value":"1"}}""")]
    public void ParseLine_WhenAPointHasNoTimeOrNoNumber_ShouldSkipIt(string line)
    {
        var expected = new ParseLineError.MalformedPoint(line);

        var error = Skipped(line);
        Assert.Equal(expected, error);
    }

    [Fact]
    public void ParseLine_WhenJsonButNotAnObject_ShouldSkipIt()
    {
        var expected = new ParseLineError.NotAPoint(string.Empty);

        var error = Skipped("[1, 2]");
        Assert.Equal(expected, error);
    }
}
