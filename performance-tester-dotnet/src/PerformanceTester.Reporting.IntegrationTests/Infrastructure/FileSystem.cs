using PerformanceTester.Functional;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// File system operations for creating and managing temporary files and directories in integration tests.
/// </summary>
public sealed class FileSystem
{
    /// <summary>
    /// Creates a temporary file path for testing. File is not created, only the path is returned.
    /// </summary>
    /// <param name="prefix">Prefix for the temp file name (e.g., "comparison-report-test")</param>
    /// <param name="extension">File extension including the dot (e.g., ".md", ".json")</param>
    /// <returns>Full path to a temporary file that doesn't exist yet</returns>
    public string CreateTempFilePath(string prefix, string extension)
    {
        var tempDir = Path.GetTempPath();
        var filename = $"{prefix}-{Guid.NewGuid():N}{extension}";
        return Path.Combine(tempDir, filename);
    }

    /// <summary>
    /// Creates a temporary directory for testing.
    /// </summary>
    /// <param name="prefix">Prefix for the temp directory name (e.g., "report-test", "PerformanceTestCharts")</param>
    /// <returns>Full path to the created temporary directory</returns>
    public string CreateTempDirectory(string prefix)
    {
        var tempDir = Path.GetTempPath();
        var directoryId = Guid.NewGuid();
        var path = Path.Combine(tempDir, $"{prefix}-{directoryId:N}");
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Creates a temporary directory holding a copy of the checked-in legacy report <c>LegacyReports/{name}/</c>: the
    /// main file and the supplementary files the tester wrote before a report was one file.
    /// </summary>
    public string CreateLegacyReportDirectory(string name)
    {
        var directory = CreateTempDirectory($"legacy-{name}");
        var legacy = Path.Combine(AppContext.BaseDirectory, "LegacyReports", name);
        foreach (var file in Directory.GetFiles(legacy))
        {
            var fileName = Path.GetFileName(file);
            var copy = Path.Combine(directory, fileName);
            File.Copy(file, copy);
        }

        return directory;
    }

    /// <summary>
    /// A folder to read reports from and write their comparison to: one the test has created, or a path it chose that
    /// isn't there.
    /// </summary>
    public ResultsSourceFolder ToSourceFolder(string directory) =>
        // The test chose the path, so it isn't empty.
        ResultsSourceFolder.Parse(directory).OrThrow();

    /// <summary>
    /// A folder the test has created, to write reports and charts to.
    /// </summary>
    public ResultsOutputFolder ToOutputFolder(string directory) =>
        // The test created the folder, so its path isn't empty.
        ResultsOutputFolder.Parse(directory).OrThrow();

    /// <summary>
    /// Best-effort cleanup of a temporary file. Does not throw exceptions.
    /// </summary>
    /// <param name="path">Path to the file to delete</param>
    public void DeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort cleanup - ignore failures
        }
    }

    /// <summary>
    /// Best-effort cleanup of a temporary directory. Does not throw exceptions.
    /// </summary>
    /// <param name="directory">Path to the directory to delete</param>
    public void DeleteTempDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup - ignore failures
        }
    }
}
