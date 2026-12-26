using Dunet;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Comparing;

/// <summary>
/// How a comparison ended.
/// </summary>
[Union]
internal partial record CompareOutcome
{
    /// <summary>The reports were compared, and the comparison written to <paramref name="Path"/>.</summary>
    partial record Saved(ReportsToCompare Reports, FilePath Path);

    /// <summary>The reports were read, but the comparison couldn't be written.</summary>
    partial record Unwritable(ReportsToCompare Reports, string Reason);

    /// <summary>The folder holds no report.</summary>
    partial record NothingToCompare;

    /// <summary>The folder isn't there.</summary>
    partial record FolderNotFound;

    /// <summary>The folder or a report in it couldn't be read.</summary>
    partial record Unreadable(string Reason);

    /// <summary>The user pressed Ctrl+C.</summary>
    partial record Cancelled;
}
