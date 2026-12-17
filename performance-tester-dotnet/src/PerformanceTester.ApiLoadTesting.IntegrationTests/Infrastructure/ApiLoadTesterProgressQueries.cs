namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress an <see cref="ApiLoadTester"/> reported, used as wait conditions.
/// </summary>
public static class ApiLoadTesterProgressQueries
{
    /// <summary>Whether k6 was reported finished (the last event of a run that wasn't cancelled).</summary>
    public static bool HasFinished(IReadOnlyList<ApiLoadTesterProgress> received) =>
        received.OfType<ApiLoadTesterProgress.TestFinished>().Any();
}
