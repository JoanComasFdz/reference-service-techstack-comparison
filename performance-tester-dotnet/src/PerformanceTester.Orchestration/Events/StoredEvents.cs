using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Events;

/// <summary>
/// Whether the service did the work it answered for in the event test, which starts from an empty database.
/// </summary>
internal static class StoredEvents
{
    /// <summary>Whether <paramref name="stored"/> is one row per event of <paramref name="published"/>.</summary>
    public static bool IsComplete(RowCount stored, EventCount published)
    {
        return stored.Value == published.Value;
    }
}
