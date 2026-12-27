using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class ResultsTableSnapshotAssertions
{
    /// <summary>A throughput above zero for each measured phase: publish, consume, read API and write API.</summary>
    public static AssertingThat<ResultsTableSnapshot> ShowsAThroughputForEveryPhase(
        this AssertingThat<ResultsTableSnapshot> assertingThat)
    {
        var results = assertingThat.InstanceToAssert;
        foreach (var (row, throughput) in new[]
                 {
                     ("Publish Throughput", results.PublishThroughput),
                     ("Consume Throughput", results.ConsumeThroughput),
                     ("API Throughput", results.ApiThroughput),
                     ("Write Throughput", results.WriteThroughput)
                 })
        {
            var aboveZero = throughput.Match(some => some.Value > 0, none => false);
            Assert.True(
                aboveZero,
                $"The results show {row} \"{ReadShown(results, row)}\", but a throughput above zero was expected.");
        }

        return assertingThat;
    }

    /// <summary>Every read and every write the API tests sent succeeded.</summary>
    public static AssertingThat<ResultsTableSnapshot> ShowsEveryApiCallSucceeded(
        this AssertingThat<ResultsTableSnapshot> assertingThat)
    {
        var results = assertingThat.InstanceToAssert;
        foreach (var (row, successRate) in new[]
                 {
                     ("Success Rate", results.SuccessRate),
                     ("Write Success Rate", results.WriteSuccessRate)
                 })
        {
            var everyCallSucceeded = successRate.Match(some => some.Value == 100, none => false);
            Assert.True(
                everyCallSucceeded,
                $"The results show {row} \"{ReadShown(results, row)}\", but \"100.0%\" was expected.");
        }

        return assertingThat;
    }

    /// <summary>
    /// The requests shown are exactly the ones <paramref name="service"/> served, without the warmup's
    /// <paramref name="warmupApiCalls"/> reads and writes: k6 lets each request in flight when the duration ends finish,
    /// and counts it.
    /// </summary>
    public static AssertingThat<ResultsTableSnapshot> ShowsTheRequestsTheServiceServed(
        this AssertingThat<ResultsTableSnapshot> assertingThat,
        FakeReferenceService service,
        Option.WarmupApiCalls warmupApiCalls)
    {
        var results = assertingThat.InstanceToAssert;
        foreach (var (row, shown, served) in new[]
                 {
                     ("Total Requests", results.TotalRequests, service.ReadsReceived),
                     ("Write Requests", results.WriteRequests, service.WritesConfirmed)
                 })
        {
            var measured = served - warmupApiCalls.Count;
            var matches = shown.Match(some => some.Value == measured, none => false);
            Assert.True(
                matches,
                $"The results show {row} \"{ReadShown(results, row)}\", but the service served {measured} after the " +
                "warmup.");
        }

        return assertingThat;
    }

    private static string ReadShown(ResultsTableSnapshot results, string row) =>
        results.Shown.GetValueOrDefault(row, "(no row)");
}
