using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Reads back the reports <see cref="ReportGenerator"/> wrote to a results folder, with the samples the comparison
/// uses. Counterpart of <see cref="ReportGenerator"/>.
/// </summary>
public sealed class TestReportLoader
{
    /// <summary>
    /// Reads every report in <paramref name="sourceFolder"/>, oldest file name first. No report is an empty list.
    /// </summary>
    /// <returns>
    /// A failure, with the file and the reason, when a report's files can't be read: one is missing, isn't valid JSON,
    /// or the folder can't be read.
    /// </returns>
    public async Task<Result<IReadOnlyList<TestReport>, string>> LoadFromFolderAsync(
        ResultsSourceFolder sourceFolder,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var mainFiles = Directory.GetFiles(sourceFolder.Value, "test-report-*.json")
                .Where(path => IsMainReport(path))
                .Order(StringComparer.Ordinal)
                .ToList();
            Result<IReadOnlyList<TestReport>, string> loaded = new Result<IReadOnlyList<TestReport>, string>.Success([]);
            foreach (var mainFile in mainFiles)
            {
                loaded = await loaded.BindAsync(reports => AppendAsync(reports, mainFile, cancellationToken));
            }

            return loaded;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<IReadOnlyList<TestReport>, string>.Failure($"Couldn't read the reports in {sourceFolder}: {ex.Message}");
        }
    }

    /// <summary>
    /// The reports read so far, and the one in <paramref name="mainFile"/>.
    /// </summary>
    private static async Task<Result<IReadOnlyList<TestReport>, string>> AppendAsync(
        IReadOnlyList<TestReport> reports,
        string mainFile,
        CancellationToken cancellationToken)
    {
        var read = await ReadReportAsync(mainFile, cancellationToken);
        return read.Select<TestReport, string, IReadOnlyList<TestReport>>(report => [.. reports, report]);
    }

    /// <summary>
    /// Reads a main file and the supplementary files present next to it; <see cref="ReportFiles.Read"/> says which
    /// ones it needs.
    /// </summary>
    private static async Task<Result<TestReport, string>> ReadReportAsync(string mainFile, CancellationToken cancellationToken)
    {
        var mainJson = await File.ReadAllTextAsync(mainFile, cancellationToken);
        var supplementary = new Dictionary<string, string>();
        foreach (var suffix in ReportFiles.SupplementarySuffixes)
        {
            var path = mainFile.Replace(".json", $".{suffix}.json", StringComparison.Ordinal);
            if (File.Exists(path))
            {
                supplementary[suffix] = await File.ReadAllTextAsync(path, cancellationToken);
            }
        }

        var mainName = Path.GetFileName(mainFile);
        return ReportFiles.Read(mainName, mainJson, supplementary);
    }

    private static bool IsMainReport(string path)
    {
        var fileName = Path.GetFileName(path);
        return ReportFiles.IsMainReport(fileName);
    }
}
