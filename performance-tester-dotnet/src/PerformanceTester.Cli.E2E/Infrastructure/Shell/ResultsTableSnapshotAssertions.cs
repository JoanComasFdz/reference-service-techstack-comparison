using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class ResultsTableSnapshotAssertions
{
    public static AssertingThat<ResultsTableSnapshot> ShowsAThroughputForEveryPhase(
        this AssertingThat<ResultsTableSnapshot> assertingThat)
    {
        var results = assertingThat.InstanceToAssert;
        foreach (var (phase, throughput) in new[]
                 {
                     ("Publish Throughput", results.PublishThroughput),
                     ("Consume Throughput", results.ConsumeThroughput),
                     ("API Throughput", results.ApiThroughput)
                 })
        {
            var aboveZero = throughput.Match(some => some.Value > 0, none => false);
            Assert.True(
                aboveZero,
                $"The results show {phase} \"{results.Shown.GetValueOrDefault(phase, "(no row)")}\", " +
                "but a throughput above zero was expected.");
        }

        return assertingThat;
    }

    public static AssertingThat<ResultsTableSnapshot> ShowsEveryApiCallSucceeded(
        this AssertingThat<ResultsTableSnapshot> assertingThat)
    {
        var results = assertingThat.InstanceToAssert;
        var everyCallSucceeded = results.SuccessRate.Match(some => some.Value == 100, none => false);
        Assert.True(
            everyCallSucceeded,
            $"The results show Success Rate \"{results.Shown.GetValueOrDefault("Success Rate", "(no row)")}\", " +
            "but \"100.0%\" was expected.");
        return assertingThat;
    }
}
