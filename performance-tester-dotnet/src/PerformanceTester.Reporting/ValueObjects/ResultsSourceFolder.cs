using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

/// <summary>
/// A results folder to read reports from, and to write their comparison to: a folder that exists.
/// </summary>
public sealed record ResultsSourceFolder : ExistingFolderPath
{
    private ResultsSourceFolder(string value) : base(value) { }

    public static Result<ResultsSourceFolder, string> Parse(string value) => Parse(value, "Results folder", v => new ResultsSourceFolder(v));
}
