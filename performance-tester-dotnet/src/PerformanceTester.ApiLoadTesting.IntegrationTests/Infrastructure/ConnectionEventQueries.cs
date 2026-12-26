using PerformanceTester.IntegrationTesting.Fakes;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the connections the fake reference service saw opened and closed, used as wait conditions.
/// </summary>
public static class ConnectionEventQueries
{
    /// <summary>Whether a connection was opened, and every opened one was closed again.</summary>
    public static bool AreAllClosed(IReadOnlyList<ConnectionEvent> received)
    {
        var opened = received.Count(connection => connection == ConnectionEvent.Opened);
        var closed = received.Count(connection => connection == ConnectionEvent.Closed);
        return opened > 0 && opened == closed;
    }
}
