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
            Assert.True(
                throughput > 0,
                $"The results show {phase} \"{results.Shown.GetValueOrDefault(phase, "(no row)")}\", " +
                "but a throughput above zero was expected.");
        }

        return assertingThat;
    }

    public static AssertingThat<ResultsTableSnapshot> ShowsEveryApiCallSucceeded(
        this AssertingThat<ResultsTableSnapshot> assertingThat)
    {
        var results = assertingThat.InstanceToAssert;
        Assert.True(
            results.SuccessRate == 100,
            $"The results show Success Rate \"{results.Shown.GetValueOrDefault("Success Rate", "(no row)")}\", " +
            "but \"100.0%\" was expected.");
        return assertingThat;
    }
}
