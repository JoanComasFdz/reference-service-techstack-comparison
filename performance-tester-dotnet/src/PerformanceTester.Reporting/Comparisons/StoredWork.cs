namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Whether a service stored the work it answered for. Each measured phase that writes starts from an empty database,
/// and a service stores one row per event and per write, so:
/// <list type="bullet">
/// <item><description>after the event test, the rows equal the events: fewer, and it answered events it didn't store
/// (or published before it committed); more, and something else wrote;</description></item>
/// <item><description>after the write API test, every successful write is a row, and no request made more than one: the
/// rows lie between the successful writes and all the requests (a request that failed or timed out may have stored its
/// row). k6 counts the request each worker has in flight when the duration ends: it lets it finish. Only an abort cuts
/// off the requests the other workers have in flight, uncounted, so an aborted test may have up to one row more per
/// other worker.</description></item>
/// </list>
/// A report written before the rows were counted has nothing to check.
/// </summary>
internal static class StoredWork
{
    /// <summary>What doesn't match, one sentence each; nothing when the rows match, or weren't counted.</summary>
    public static IReadOnlyList<string> FindMismatches(TestReport report)
    {
        var events = FindEventsMismatch(report);
        var writes = FindWritesMismatch(report);
        return [.. events, .. writes];
    }

    private static IEnumerable<string> FindEventsMismatch(TestReport report)
    {
        var expected = report.Configuration.NumEvents;
        if (report.Results.Phase2Consume.EventsStored is { } stored && stored != expected)
        {
            var storedText = Formatting.FormatCount(stored);
            var expectedText = Formatting.FormatCount(expected);
            yield return $"{storedText} rows stored for {expectedText} events";
        }
    }

    private static IEnumerable<string> FindWritesMismatch(TestReport report)
    {
        if (report.Results.Phase4WriteApi is not { RowsStored: { } stored } write)
        {
            yield break;
        }

        var cutOff = write.WasAborted ? report.Configuration.ApiConcurrentWorkers - 1 : 0;
        var mostRows = write.TotalRequests + cutOff;
        if (stored < write.SuccessCount || stored > mostRows)
        {
            var storedText = Formatting.FormatCount(stored);
            var successful = Formatting.FormatCount(write.SuccessCount);
            var total = Formatting.FormatCount(write.TotalRequests);
            yield return $"{storedText} rows stored for {successful} successful writes of {total} write requests";
        }
    }
}
