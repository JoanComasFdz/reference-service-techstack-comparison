using System.Text.Json;
using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// How the report files are written and read: snake_case names, two-space indentation, nulls left out, and sample
/// timestamps without a time zone (<see cref="Iso8601DateTimeConverter"/>).
/// </summary>
internal static class ReportJson
{
    /// <summary>The options the report files are written with.</summary>
    public static readonly JsonSerializerOptions Writing = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new Iso8601DateTimeConverter() },
    };

    /// <summary>The options the report files are read with.</summary>
    public static readonly JsonSerializerOptions Reading = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new Iso8601DateTimeConverter() },
    };
}
