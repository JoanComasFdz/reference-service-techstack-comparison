using Dunet;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Why <see cref="TestReportLoader.LoadFromFolderAsync"/> couldn't read the reports.
/// </summary>
[Union]
public partial record LoadError
{
    /// <summary>The folder isn't there.</summary>
    /// <param name="Folder">The folder that was looked for.</param>
    partial record FolderNotFound(ResultsSourceFolder Folder);

    /// <summary>The folder or a report in it couldn't be read.</summary>
    /// <param name="Reason">What couldn't be read, and why.</param>
    partial record Unreadable(string Reason);
}
