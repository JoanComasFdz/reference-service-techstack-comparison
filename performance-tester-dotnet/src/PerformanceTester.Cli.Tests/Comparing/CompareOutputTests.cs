using PerformanceTester.Cli.Comparing;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Functional;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Tests.Comparing;

public sealed class CompareOutputTests
{
    // "." isn't empty.
    private static readonly ResultsSourceFolder Folder = ResultsSourceFolder.Parse(".").OrThrow();

    private static readonly IReadOnlyList<TestReport> TwoReports = [Reports.BuildMeasured(), Reports.BuildMeasured()];

    // Two reports are at least one.
    private static readonly ReportsToCompare Two = ReportsToCompare.Parse(TwoReports).OrThrow();

    public sealed class DescribeEnding
    {
        [Fact]
        public void Saved_SaysHowManyReportsAndWhere()
        {
            var path = FilePath.Parse("./test-results/comparison.md").OrThrow();
            var saved = new CompareOutcome.Saved(Two, path);
            IReadOnlyList<string> expected = ["  Loaded 2 test report(s)", "{Green:[OK] Comparison report saved to: ./test-results/comparison.md}"];

            var ending = CompareOutput.DescribeEnding(saved, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Success, ending.ExitCode);
        }

        [Fact]
        public void TheComparisonCantBeWritten_SaysWhyAndExitWith1()
        {
            var unwritable = new CompareOutcome.Unwritable(Two, "disk full");
            IReadOnlyList<string> expected = ["  Loaded 2 test report(s)", "{Red:[ERROR] Error writing the comparison: disk full}"];

            var ending = CompareOutput.DescribeEnding(unwritable, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Error, ending.ExitCode);
        }

        [Fact]
        public void ThereIsNothingToCompare_WarnsWithAHint()
        {
            var nothing = new CompareOutcome.NothingToCompare();
            IReadOnlyList<string> expected =
            [
                "{Yellow:[WARN] No test report files found in: .}",
                "Run 'performance-tester test' first to generate reports.",
            ];

            var ending = CompareOutput.DescribeEnding(nothing, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Error, ending.ExitCode);
        }

        [Fact]
        public void TheFolderIsNotThere_SaysItWasNotFoundAndExitsWith1()
        {
            var folderNotFound = new CompareOutcome.FolderNotFound();
            IReadOnlyList<string> expected = ["{Red:[ERROR] Results folder not found: .}"];

            var ending = CompareOutput.DescribeEnding(folderNotFound, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Error, ending.ExitCode);
        }

        [Fact]
        public void AReportCantBeRead_SaysWhy()
        {
            var unreadable = new CompareOutcome.Unreadable("test-report-1.json isn't valid JSON");
            IReadOnlyList<string> expected = ["{Red:[ERROR] Error reading the reports: test-report-1.json isn't valid JSON}"];

            var ending = CompareOutput.DescribeEnding(unreadable, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Error, ending.ExitCode);
        }

        [Fact]
        public void Cancelled_WarnsAndExitWith130()
        {
            var cancelled = new CompareOutcome.Cancelled();
            IReadOnlyList<string> expected = ["{Yellow:[WARN] Operation cancelled by user}"];

            var ending = CompareOutput.DescribeEnding(cancelled, Folder);
            var shown = Shown.ReadTexts(ending.Lines);
            Assert.Equal(expected, shown);
            Assert.Equal(ExitCode.Cancelled, ending.ExitCode);
        }
    }
}
