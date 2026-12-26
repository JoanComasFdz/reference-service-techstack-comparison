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
    /// <see cref="LoadError.FolderNotFound"/> when the folder isn't there; <see cref="LoadError.Unreadable"/>, with the
    /// file and the reason, when a report can't be read: its file (or, for a legacy report, one of its supplementary
    /// files) is missing or isn't valid JSON, or the folder can't be read.
    /// </returns>
    public static async Task<Result<IReadOnlyList<TestReport>, LoadError>> LoadFromFolderAsync(
        ResultsSourceFolder sourceFolder,
        CancellationToken cancellationToken = default)
    {
        var listed = ListReportFiles(sourceFolder);
        return await listed.BindAsync(reportFiles => LoadAllAsync(sourceFolder, reportFiles, cancellationToken));
    }

    /// <summary>
    /// The report files in <paramref name="sourceFolder"/>, oldest file name first. Whether the folder exists is found
    /// out here, by listing it, not checked before.
    /// </summary>
    private static Result<IReadOnlyList<string>, LoadError> ListReportFiles(ResultsSourceFolder sourceFolder)
    {
        try
        {
            var reportFiles = Directory.GetFiles(sourceFolder.Value, $"{ReportFiles.Prefix}*.json")
                .Where(path => IsReport(path))
                .Order(StringComparer.Ordinal)
                .ToList();
            return new Result<IReadOnlyList<string>, LoadError>.Success(reportFiles);
        }
        catch (DirectoryNotFoundException)
        {
            var notFound = new LoadError.FolderNotFound(sourceFolder);
            return new Result<IReadOnlyList<string>, LoadError>.Failure(notFound);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            var unreadable = new LoadError.Unreadable($"Couldn't read the reports in {sourceFolder}: {ex.Message}");
            return new Result<IReadOnlyList<string>, LoadError>.Failure(unreadable);
        }
    }

    /// <summary>
    /// Reads <paramref name="reportFiles"/> in order; the first that can't be read stops the rest.
    /// </summary>
    private static async Task<Result<IReadOnlyList<TestReport>, LoadError>> LoadAllAsync(
        ResultsSourceFolder sourceFolder,
        IReadOnlyList<string> reportFiles,
        CancellationToken cancellationToken)
    {
        try
        {
            Result<IReadOnlyList<TestReport>, string> loaded = new Result<IReadOnlyList<TestReport>, string>.Success([]);
            foreach (var reportFile in reportFiles)
            {
                loaded = await loaded.BindAsync(reports => AppendAsync(reports, reportFile, cancellationToken));
            }

            return loaded.MapError(ToUnreadable);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            var unreadable = new LoadError.Unreadable($"Couldn't read the reports in {sourceFolder}: {ex.Message}");
            return new Result<IReadOnlyList<TestReport>, LoadError>.Failure(unreadable);
        }
    }

    private static LoadError ToUnreadable(string reason) => new LoadError.Unreadable(reason);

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
            var text = await ReadIfPresentAsync(path, cancellationToken);
            text.Tap(found => legacyFiles[suffix] = found);
        }

        return ReportFiles.Read(name, json, legacyFiles);
    }

    /// <summary>The text of <paramref name="path"/>; none when there is no such file (a new-format report).</summary>
    private static async Task<Option<string>> ReadIfPresentAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken);
            return new Option<string>.Some(text);
        }
        catch (FileNotFoundException)
        {
            return new Option<string>.None();
        }
    }

    private static bool IsReport(string path)
    {
        var fileName = Path.GetFileName(path);
        return ReportFiles.IsReport(fileName);
    }
}
