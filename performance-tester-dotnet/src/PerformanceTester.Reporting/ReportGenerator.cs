using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Writes a test's report to the results folder: a main JSON file and six supplementary ones, one per series of
/// samples (<see cref="ReportFiles"/> decides their names and content).
/// </summary>
public sealed class ReportGenerator
{
    /// <summary>
    /// Writes the report's seven files to <paramref name="outputFolder"/>, creating it if needed.
    /// </summary>
    /// <returns>A failure, with the reason, when the folder or a file can't be written.</returns>
    public async Task<Result<Unit, string>> GenerateReportAsync(
        ResultsOutputFolder outputFolder,
        TestReport testReport,
        CancellationToken cancellationToken = default)
    {
        var files = ReportFiles.Write(testReport);
        try
        {
            Directory.CreateDirectory(outputFolder.Value);
            foreach (var file in files)
            {
                var path = Path.Combine(outputFolder.Value, file.Name);
                await File.WriteAllTextAsync(path, file.Json, cancellationToken);
            }

            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<Unit, string>.Failure($"Couldn't write the report to {outputFolder}: {ex.Message}");
        }
    }
}
