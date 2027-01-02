using PerformanceTester.Functional;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>What the service stored in a phase: the rows counted after it, less the rows the seed file loaded. Pure.</summary>
internal static class StoredRows
{
    /// <summary>
    /// The rows of <paramref name="counted"/> that the seed didn't load. A service that deleted seeded rows stored
    /// fewer than it answered for, so the difference never goes below zero.
    /// </summary>
    public static RowCount Subtract(RowCount counted, RowCount seeded)
    {
        var stored = Math.Max(counted.Value - seeded.Value, 0);
        // Never negative.
        return RowCount.Parse(stored).OrThrow();
    }
}
