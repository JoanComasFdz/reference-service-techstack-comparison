using System.Text.Json;
using JoanComasFdz.AssertingThat;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the folder a test run writes its report files to.
/// </summary>
public static class ResultsFolderAssertions
{
    /// <summary>
    /// Asserts that the folder doesn't exist yet.
    /// </summary>
    public static AssertingThat<ResultsFolder> DoesNotExist(
        this AssertingThat<ResultsFolder> assertingThat)
    {
        var path = assertingThat.InstanceToAssert.Path;
        Assert.False(Directory.Exists(path), $"Results folder should NOT exist before test: {path}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the folder exists and holds at least one file.
    /// </summary>
    public static AssertingThat<ResultsFolder> HoldsReportFiles(
        this AssertingThat<ResultsFolder> assertingThat)
    {
        var path = assertingThat.InstanceToAssert.Path;
        Assert.True(Directory.Exists(path), $"Results folder should exist: {path}");
        var files = Directory.GetFiles(path);
        Assert.NotEmpty(files);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the folder holds every report file: exactly one JSON report and one chart PNG.
    /// </summary>
    public static AssertingThat<ResultsFolder> HoldsEveryReportFile(
        this AssertingThat<ResultsFolder> assertingThat)
    {
        var path = assertingThat.InstanceToAssert.Path;
        Assert.True(Directory.Exists(path), $"Results folder should exist: {path}");
        var files = Directory.GetFiles(path);
        var names = files.Select(Path.GetFileName);
        var fileNames = string.Join(", ", names);
        var charts = files.Count(file => file.EndsWith(".chart.png"));
        var reports = files.Count(file => file.EndsWith(".json"));
        Assert.True(
            charts == 1 && reports == 1 && files.Length == 2,
            $"Expected one JSON report and one chart, found: {fileNames}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the folder holds JSON files and that every one of them parses.
    /// </summary>
    public static async Task HoldsOnlyValidJson(
        this AssertingThat<ResultsFolder> assertingThat)
    {
        var jsonFiles = Directory.GetFiles(assertingThat.InstanceToAssert.Path, "*.json");
        Assert.NotEmpty(jsonFiles);
        var invalidFiles = new List<string>();
        foreach (var jsonFile in jsonFiles)
        {
            var content = await File.ReadAllTextAsync(jsonFile);
            try
            {
                using var document = JsonDocument.Parse(content);
                Assert.NotEqual(JsonValueKind.Undefined, document.RootElement.ValueKind);
            }
            catch (JsonException ex)
            {
                invalidFiles.Add($"{Path.GetFileName(jsonFile)}: {ex.Message}");
            }
        }

        Assert.Empty(invalidFiles);
    }
}
