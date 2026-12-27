using Dunet;
using PerformanceTester.Orchestration;
using PerformanceTester.Reporting;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// How a test run ended.
/// </summary>
[Union]
internal partial record TestOutcome
{
    /// <summary>
    /// Every phase ran, and the report was written (an aborted API test included, which exits 4), with what the user
    /// should know about the run.
    /// </summary>
    partial record Measured(TestReport Report, IReadOnlyList<RunWarning> Warnings);

    /// <summary>A phase failed, and the run stopped there.</summary>
    partial record Failed(TestRunError Error);

    /// <summary>The user pressed Ctrl+C.</summary>
    partial record Cancelled;
}
