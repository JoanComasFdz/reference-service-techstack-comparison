using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Writes a report's dates (the test date and the samples' times) in ISO 8601 without a time zone, as the Python
/// tester wrote sample times: <c>yyyy-MM-ddTHH:mm:ss.ffffff</c>, for example <c>2025-11-13T14:25:30.100000</c>. Every
/// date in a report is UTC. Reads any date <see cref="DateTime.TryParse(string?, IFormatProvider?, DateTimeStyles, out DateTime)"/>
/// accepts, so a legacy main file's <c>yyyy-MM-dd HH:mm:ss</c> test date reads too.
/// </summary>
internal sealed class Iso8601DateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
            ? value
            : throw new JsonException($"Not a date and time: '{text}'");
    }

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        // Format: yyyy-MM-ddTHH:mm:ss.ffffff (no timezone)
        // All timestamps in this codebase are UTC. We do NOT call .ToUniversalTime()
        // because DateTime values with Kind=Unspecified (from DateTimeOffset.DateTime
        // or DateTime.Parse) would be incorrectly shifted by the local timezone offset.
        var formatted = value.ToString("yyyy-MM-ddTHH:mm:ss.ffffff", CultureInfo.InvariantCulture);
        writer.WriteStringValue(formatted);
    }
}
