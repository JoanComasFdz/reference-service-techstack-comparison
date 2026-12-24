using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// A test's report file, <c>test-report-{timestamp}-{service}.json</c>: the whole <see cref="TestReport"/>, samples
/// included, as one snake_case JSON, with values rounded half to even. Nothing is computed here: the summary the
/// comparison and the chart read (<see cref="TestReport.Summary"/>) was computed when the test ended. Reports written before this format, as a
/// main file and seven supplementary files, are read by <see cref="LegacyReportFiles"/>.
/// </summary>
internal static class ReportFiles
{
    /// <summary>What every report file name starts with: the reports, their charts and the comparison.</summary>
    public const string Prefix = "test-report-";

    // Only a report in this format has it; a legacy main file keeps its samples in the supplementary files.
    private const string SamplesProperty = "events_throughput_samples";

    /// <summary>
    /// The file's name: <c>test-report-{yyyyMMdd_HHmmss}-{service}.json</c>, with the service's name made safe for a
    /// file name.
    /// </summary>
    public static string ToFileName(TestReport report) => $"{ToBaseName(report)}.json";

    /// <summary>
    /// The name the report's other files (the chart) start with: <c>test-report-{yyyyMMdd_HHmmss}-{service}</c>.
    /// </summary>
    public static string ToBaseName(TestReport report)
    {
        var timestamp = report.TestDate.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var service = ReportFileName.Sanitize(report.MonitoredProcess.Name);
        return $"{Prefix}{timestamp}-{service}";
    }

    /// <summary>
    /// Whether <paramref name="fileName"/> is a report, not one of the supplementary files next to a legacy one.
    /// </summary>
    public static bool IsReport(string fileName)
    {
        return fileName.StartsWith(Prefix, StringComparison.Ordinal)
        && fileName.EndsWith(".json", StringComparison.Ordinal)
        && !LegacyReportFiles.IsSupplementary(fileName);
    }

    /// <summary>
    /// The file for <paramref name="report"/>, rounded.
    /// </summary>
    public static ReportFile Write(TestReport report)
    {
        var rounded = Rounding.RoundReport(report);
        var json = JsonSerializer.Serialize(rounded, ReportJson.Writing);
        var name = ToFileName(report);
        return new ReportFile(name, json);
    }

    /// <summary>
    /// The report read back from its file, or why it couldn't be. A legacy main file is read with the supplementary
    /// files next to it (<see cref="LegacyReportFiles.Read"/> says which it needs); a report in this format ignores
    /// them. Its text is cleaned (<see cref="ReportText.Clean"/>): a file someone edited can't put a line break in a
    /// name.
    /// </summary>
    /// <param name="name">The file's name, for the failure.</param>
    /// <param name="json">The file.</param>
    /// <param name="legacyFiles">The text of the legacy supplementary files next to it, by suffix.</param>
    public static Result<TestReport, string> Read(string name, string json, IReadOnlyDictionary<string, string> legacyFiles)
    {
        var read =
            from node in Parse(name, json)
            from report in Deserialize<TestReport>(name, node)
            from complete in node.ContainsKey(SamplesProperty)
                ? new Result<TestReport, string>.Success(report)
                : LegacyReportFiles.Read(name, report, legacyFiles)
            select complete;
        return read.Select(ReportText.Clean);
    }

    /// <summary>
    /// The JSON in a file, deserialized, or why it couldn't be.
    /// </summary>
    public static Result<T, string> Deserialize<T>(string name, JsonNode? node)
    {
        try
        {
            var content = node.Deserialize<T>(ReportJson.Reading);
            return content is null
                ? new Result<T, string>.Failure($"{name} is empty")
                : new Result<T, string>.Success(content);
        }
        catch (JsonException ex)
        {
            return new Result<T, string>.Failure($"{name} isn't a valid report file: {ex.Message}");
        }
    }

    /// <summary>
    /// The file's JSON object, or why it isn't one.
    /// </summary>
    public static Result<JsonObject, string> Parse(string name, string json)
    {
        try
        {
            return JsonNode.Parse(json) is JsonObject node
                ? new Result<JsonObject, string>.Success(node)
                : new Result<JsonObject, string>.Failure($"{name} isn't a valid report file: not a JSON object");
        }
        catch (JsonException ex)
        {
            return new Result<JsonObject, string>.Failure($"{name} isn't a valid report file: {ex.Message}");
        }
    }
}
