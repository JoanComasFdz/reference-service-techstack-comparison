namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Whether a service stored the work it answered for. Each measured phase that writes starts from an empty database,
/// and a service stores one row per event and per write, so:
/// <list type="bullet">
/// <item><description>after the event test, the rows equal the events: fewer, and it answered events it didn't store
/// (or published before it committed); more, and something else wrote;</description></item>
/// <item><description>after the write API test, every successful write is a row, and no request made more than one: the
/// rows lie between the successful writes and all the requests, plus one per API worker (a request that failed or timed
/// out may have stored its row, and so may the request each worker had in flight when k6 stopped, which k6 doesn't
/// count).</description></item>
/// </list>
/// A report written before the rows were counted has nothing to check.
/// </summary>
internal static class StoredWork
{
    /// <summary>What doesn't match, one sentence each; nothing when the rows match, or weren't counted.</summary>
    public static IReadOnlyList<string> Mismatches(TestReport report)
    {
        var events = EventsMismatch(report);
        var writes = WritesMismatch(report);
        return [.. events, .. writes];
    }

    private static IEnumerable<string> EventsMismatch(TestReport report)
    {
        var expected = report.Configuration.NumEvents;
        if (report.Results.Phase2Consume.EventsStored is { } stored && stored != expected)
        {
            var storedText = Formatting.Count(stored);
            var expectedText = Formatting.Count(expected);
            yield return $"{storedText} rows stored for {expectedText} events";
        }
    }

    private static IEnumerable<string> WritesMismatch(TestReport report)
    {
        if (report.Results.Phase4WriteApi is not { RowsStored: { } stored } write)
        {
            yield break;
        }

        var mostRows = write.TotalRequests + report.Configuration.ApiConcurrentWorkers;
        if (stored < write.SuccessCount || stored > mostRows)
        {
            var storedText = Formatting.Count(stored);
            var successful = Formatting.Count(write.SuccessCount);
            var total = Formatting.Count(write.TotalRequests);
            yield return $"{storedText} rows stored for {successful} successful writes of {total} write requests";
        }
    }
}
