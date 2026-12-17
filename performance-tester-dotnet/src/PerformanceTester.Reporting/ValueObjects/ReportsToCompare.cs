using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.ValueObjects;

/// <summary>
/// The reports a comparison compares: at least one. A folder without reports has nothing to compare, and is told
/// apart where the reports are read, once, by <see cref="Parse"/>.
/// </summary>
public sealed record ReportsToCompare
{
    private ReportsToCompare(IReadOnlyList<TestReport> value) => Value = value;

    /// <summary>The reports, in the order they were read; never empty.</summary>
    public IReadOnlyList<TestReport> Value { get; }

    /// <summary>The reports, when there is at least one.</summary>
    public static Result<ReportsToCompare, string> Parse(IReadOnlyList<TestReport> reports)
    {
        if (reports.Count == 0)
        {
            return new Result<ReportsToCompare, string>.Failure("There are no reports to compare");
        }

        IReadOnlyList<TestReport> copy = [.. reports];
        var toCompare = new ReportsToCompare(copy);
        return new Result<ReportsToCompare, string>.Success(toCompare);
    }

    /// <summary>How many reports there are: a list has no single underlying value to print.</summary>
    public override string ToString() => $"{Value.Count} report(s)";
}
