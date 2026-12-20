using System.Text.Json;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.ApiLoadTesting.K6.K6Point, PerformanceTester.ApiLoadTesting.K6.ParseLineError>;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// Reads the lines k6 writes with <c>--out json=-</c>, such as
/// <c>{"metric":"http_reqs","type":"Point","data":{"time":"…","value":1,"tags":{…}}}</c>.
/// </summary>
/// <remarks>
/// k6 writes 14 points per request and the load test uses 3 of them. A point's line starts with its metric's name, so
/// the others are skipped by that name, without parsing their JSON: parsing every line cost the tester about a third
/// of a core at 6,000 requests a second, CPU taken from the machine the service runs on.
/// </remarks>
internal static class K6Output
{
    private const string PointPrefix = "{\"metric\":\"";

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

        if (LeadingMetric(line) is { } leading && !IsUsed(leading))
        {
            var unused = new ParseLineError.IrrelevantMetric(leading);
            return new Failure(unused);
        }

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
        var type = StringProperty(root, "type");
        if (type != "Point")
        {
            var notAPoint = new ParseLineError.NotAPoint(type);
            return new Failure(notAPoint);
        }

        var metric = StringProperty(root, "metric");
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
        var point = ToPoint(metric, time, value);
        return new Success(point);
    }

    /// <summary>
    /// The metric's name when <paramref name="line"/> starts the way k6 starts a point's line; null otherwise, and the
    /// line is parsed in full.
    /// </summary>
    private static string? LeadingMetric(string line)
    {
        if (!line.StartsWith(PointPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var nameStart = PointPrefix.Length;
        var nameLength = line.AsSpan(nameStart).IndexOf('"');
        return nameLength < 0 ? null : line.Substring(nameStart, nameLength);
    }

    private static bool IsUsed(string metric) => metric is "http_reqs" or "http_req_duration" or "http_req_failed" or "vus";

    private static K6Point ToPoint(string metric, DateTimeOffset time, double value) => metric switch
    {
        "http_reqs" => new K6Point.RequestMade(time),
        "http_req_duration" => new K6Point.RequestTimed(time, value),
        "http_req_failed" => new K6Point.RequestChecked(time, value > 0),
        // Only "vus" is left: IsUsed checked the name. k6 counts virtual users as a whole number.
        _ => new K6Point.VirtualUsersSampled(time, (int)value),
    };

    private static string StringProperty(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(name, out var property)
            && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;
}
