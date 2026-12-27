using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration;

/// <summary>A run that was measured: its report, as written to the results folder, and what its user should know.</summary>
public sealed record MeasuredRun(TestReport Report, IReadOnlyList<RunWarning> Warnings);
