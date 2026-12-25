using System.Text.Json;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.ApiLoadTesting.K6.K6Point, PerformanceTester.ApiLoadTesting.K6.ParseLineError>;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Reads the lines k6 writes with <c>--out json=-</c>, such as
/// <c>{"metric":"http_reqs","type":"Point","data":{"time":"…","value":1,"tags":{"expected_response":"true"}}}</c>.
/// </summary>
/// <remarks>
/// k6 writes 14 points per request and the load test uses 2 of them: <c>http_reqs</c> and <c>http_req_duration</c>,
/// whose <c>expected_response</c> tag says whether the request succeeded, so <c>http_req_failed</c> isn't needed. A point's line starts with its metric's name, so
/// the others are skipped by that name, without parsing their JSON: parsing every line cost the tester about a third
/// of a core at 6,000 requests a second, CPU taken from the machine the service runs on. <see cref="IsUnusedPoint"/>
/// checks the name on the bytes k6 wrote, so <see cref="K6OutputLines"/> drops those lines before they become strings.
/// </remarks>
internal static class K6Output
{
    private const string PointPrefix = "{\"metric\":\"";

    private static ReadOnlySpan<byte> PointPrefixBytes => "{\"metric\":\""u8;

    /// <summary>
    /// Whether <paramref name="line"/>, in the UTF-8 k6 writes, is a point of a metric the load test doesn't use, by its
    /// first bytes. Any other line, even one that isn't JSON, is for <see cref="ParseLine"/> to read.
    /// </summary>
    public static bool IsUnusedPoint(ReadOnlySpan<byte> line)
    {
        if (!line.StartsWith(PointPrefixBytes))
        {
            return false;
        }

        var name = line[PointPrefixBytes.Length..];
        var nameLength = name.IndexOf((byte)'"');
        return nameLength >= 0 && !IsUsed(name[..nameLength]);
    }

    /// <summary>
    /// The measurement on <paramref name="line"/>, or why there is none.
    /// </summary>
    public static Result<K6Point, ParseLineError> ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            var empty = new ParseLineError.EmptyLine();
            return new Failure(empty);
        }

        var leading = ReadLeadingMetric(line);
        return leading.Match(named => ParseNamedPoint(line, named.Value), unnamed => ParseJson(line));
    }

    /// <summary>A line that starts with a metric's name: skipped when the tester doesn't use it, parsed otherwise.</summary>
    private static Result<K6Point, ParseLineError> ParseNamedPoint(string line, string metric)
    {
        if (!IsUsed(metric))
        {
            var unused = new ParseLineError.IrrelevantMetric(metric);
            return new Failure(unused);
        }

        return ParseJson(line);
    }

    private static Result<K6Point, ParseLineError> ParseJson(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            return ToPoint(document.RootElement, line);
        }
        catch (JsonException)
        {
            var invalid = new ParseLineError.InvalidJson(line);
            return new Failure(invalid);
        }
    }

    private static Result<K6Point, ParseLineError> ToPoint(JsonElement root, string line)
    {
        var type = ReadStringProperty(root, "type");
        if (type != "Point")
        {
            var notAPoint = new ParseLineError.NotAPoint(type);
            return new Failure(notAPoint);
        }

        var metric = ReadStringProperty(root, "metric");
        if (!IsUsed(metric))
        {
            var irrelevant = new ParseLineError.IrrelevantMetric(metric);
            return new Failure(irrelevant);
        }

        if (!root.TryGetProperty("data", out var data)
            || !data.TryGetProperty("time", out var timeElement)
            || !timeElement.TryGetDateTimeOffset(out var time)
            || !data.TryGetProperty("value", out var valueElement)
            || valueElement.ValueKind != JsonValueKind.Number)
        {
            var malformed = new ParseLineError.MalformedPoint(line);
            return new Failure(malformed);
        }

        var value = valueElement.GetDouble();
        var succeeded = HasSucceeded(data);
        var point = ToPoint(metric, time, value, succeeded);
        return new Success(point);
    }

    /// <summary>
    /// The metric's name when <paramref name="line"/> starts the way k6 starts a point's line; none otherwise, and the
    /// line is parsed in full.
    /// </summary>
    private static Option<string> ReadLeadingMetric(string line)
    {
        if (!line.StartsWith(PointPrefix, StringComparison.Ordinal))
        {
            return new Option<string>.None();
        }

        var nameStart = PointPrefix.Length;
        var nameLength = line.AsSpan(nameStart).IndexOf('"');
        return nameLength < 0 ? new Option<string>.None() : line.Substring(nameStart, nameLength);
    }

    private static bool IsUsed(string metric) => metric is "http_reqs" or "http_req_duration" or "vus";

    private static bool IsUsed(ReadOnlySpan<byte> metric)
    {
        return metric.SequenceEqual("http_reqs"u8) || metric.SequenceEqual("http_req_duration"u8) || metric.SequenceEqual("vus"u8);
    }

    /// <summary>
    /// Whether the point's <c>expected_response</c> tag is <c>true</c>. Without the tag the request doesn't count as a
    /// success: a script that lost it shows every request failed, rather than every failure succeeded.
    /// </summary>
    private static bool HasSucceeded(JsonElement data)
    {
        return data.TryGetProperty("tags", out var tags)
            && tags.ValueKind == JsonValueKind.Object
            && ReadStringProperty(tags, "expected_response") == "true";
    }

    private static K6Point ToPoint(string metric, DateTimeOffset time, double value, bool succeeded) => metric switch
    {
        "http_reqs" => new K6Point.RequestMade(time, succeeded),
        "http_req_duration" => new K6Point.RequestTimed(time, value, succeeded),
        // Only "vus" is left: IsUsed checked the name. k6 counts virtual users as a whole number.
        _ => new K6Point.VirtualUsersSampled(time, (int)value),
    };

    private static string ReadStringProperty(JsonElement element, string name)
    {
        return element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;
    }
}
