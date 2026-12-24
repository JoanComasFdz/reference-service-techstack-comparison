using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Reads back the reports <see cref="ReportGenerator"/> wrote to a results folder, with the samples the comparison
/// uses. Counterpart of <see cref="ReportGenerator"/>.
/// </summary>
public static class TestReportLoader
{
    /// <summary>
    /// Reads every report in <paramref name="sourceFolder"/>, oldest file name first. No report is an empty list.
    /// </summary>
    /// <returns>
    /// A failure, with the file and the reason, when a report can't be read: its file (or, for a legacy report, one of
    /// its supplementary files) is missing or isn't valid JSON, or the folder can't be read.
    /// </returns>
    public static async Task<Result<IReadOnlyList<TestReport>, string>> LoadFromFolderAsync(
        ResultsSourceFolder sourceFolder,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var reportFiles = Directory.GetFiles(sourceFolder.Value, $"{ReportFiles.Prefix}*.json")
                .Where(path => IsReport(path))
                .Order(StringComparer.Ordinal)
                .ToList();
            Result<IReadOnlyList<TestReport>, string> loaded = new Result<IReadOnlyList<TestReport>, string>.Success([]);
            foreach (var reportFile in reportFiles)
            {
                loaded = await loaded.BindAsync(reports => AppendAsync(reports, reportFile, cancellationToken));
            }

            return loaded;
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<IReadOnlyList<TestReport>, string>.Failure($"Couldn't read the reports in {sourceFolder}: {ex.Message}");
        }
    }

    /// <summary>
    /// The reports read so far, and the one in <paramref name="reportFile"/>.
    /// </summary>
    private static async Task<Result<IReadOnlyList<TestReport>, string>> AppendAsync(
        IReadOnlyList<TestReport> reports,
        string reportFile,
        CancellationToken cancellationToken)
    {
        var read = await ReadReportAsync(reportFile, cancellationToken);
        return read.Select<TestReport, string, IReadOnlyList<TestReport>>(report => [.. reports, report]);
    }

    /// <summary>
    /// Reads a report's file, and the legacy supplementary files present next to it, which only a legacy report needs
    /// (<see cref="ReportFiles.Read"/>).
    /// </summary>
    private static async Task<Result<TestReport, string>> ReadReportAsync(string reportFile, CancellationToken cancellationToken)
    {
        var json = await File.ReadAllTextAsync(reportFile, cancellationToken);
        var folder = Path.GetDirectoryName(reportFile) ?? string.Empty;
        var name = Path.GetFileName(reportFile);
        var legacyFiles = new Dictionary<string, string>();
        foreach (var suffix in LegacyReportFiles.Suffixes)
        {
            var supplementaryName = LegacyReportFiles.ToSupplementaryName(name, suffix);
            var path = Path.Combine(folder, supplementaryName);
            if (File.Exists(path))
            {
                legacyFiles[suffix] = await File.ReadAllTextAsync(path, cancellationToken);
            }
        }

        return ReportFiles.Read(name, json, legacyFiles);
    }

    private static bool IsReport(string path)
    {
        var fileName = Path.GetFileName(path);
        return ReportFiles.IsReport(fileName);
    }
}
