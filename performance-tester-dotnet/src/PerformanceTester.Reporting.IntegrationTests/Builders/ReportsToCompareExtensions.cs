using PerformanceTester.Functional;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// The reports a test compares.
/// </summary>
internal static class ReportsToCompareExtensions
{
    /// <summary><paramref name="reports"/> as the reports to compare.</summary>
    public static ReportsToCompare ToCompare(this IReadOnlyList<TestReport> reports) =>
        // Every test compares at least one report it built or wrote.
        ReportsToCompare.Parse(reports).OrThrow();
}
