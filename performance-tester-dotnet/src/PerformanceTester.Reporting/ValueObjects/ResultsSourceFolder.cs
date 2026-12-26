using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

/// <summary>
/// A results folder to read reports from, and to write their comparison to. Parsing checks only the path: whether the
/// folder exists is found out where it is read (<see cref="TestReportLoader"/>), since it can be gone by then.
/// </summary>
public sealed record ResultsSourceFolder : FolderPath
{
    private ResultsSourceFolder(string value) : base(value) { }

    public static Result<ResultsSourceFolder, string> Parse(string value) => Parse(value, "Results folder", v => new ResultsSourceFolder(v));
}
