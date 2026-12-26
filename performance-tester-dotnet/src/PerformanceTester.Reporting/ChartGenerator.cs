using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Draws a test's chart from its report and writes it next to the report's files: five stacked panels (throughput, then
/// the CPU and memory of the service, RabbitMQ, PostgreSQL and the machine), with the phases marked.
/// </summary>
/// <remarks>
/// The chart is drawn from the report's samples, in memory; it doesn't read the report's files. A report read back with
/// <see cref="TestReportLoader"/> draws the same chart, shifted by up to 1 s: <c>test_date</c> is stored to the second.
/// </remarks>
public sealed partial class ChartGenerator
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Metrics chart saved to: {Path}")]
    private partial void LogChartWritten(string path);

    private readonly ILogger<ChartGenerator> _logger;

    /// <summary>Creates the generator; <see cref="ServiceCollectionExtensions.AddReporting"/> registers it.</summary>
    public ChartGenerator(ILogger<ChartGenerator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Writes the chart of <paramref name="testReport"/> to <paramref name="outputFolder"/>, creating it if needed.
    /// </summary>
    /// <returns>The chart's path; a failure, with the reason, when it can't be written.</returns>
    public async Task<Result<FilePath, string>> GenerateChartAsync(
        ResultsOutputFolder outputFolder,
        TestReport testReport,
        CancellationToken cancellationToken = default)
    {
        var chart = ChartContent.Build(testReport);
        var plots = PanelDrawing.Draw(chart);
        var png = ChartImage.Encode(plots, chart);
        var fileName = ChartContent.ToFileName(testReport);
        var path = Path.Combine(outputFolder.Value, fileName);
        try
        {
            Directory.CreateDirectory(outputFolder.Value);
            await File.WriteAllBytesAsync(path, png, cancellationToken);
            LogChartWritten(path);
            // The file was just written there, so the path is valid.
            var written = FilePath.Parse(path).OrThrow();
            return new Result<FilePath, string>.Success(written);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<FilePath, string>.Failure($"Couldn't write the chart to {outputFolder}: {ex.Message}");
        }
    }
}
