using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the progress a test run reports.
/// </summary>
public static class OrchestrationAssertions
{
    /// <summary>
    /// Asserts that <paramref name="expected"/> was reported in this order, other reports allowed in between.
    /// </summary>
    public static AssertingThat<ProgressRecorder<TestRunProgress>> ReportedPhasesInOrder(
        this AssertingThat<ProgressRecorder<TestRunProgress>> assertingThat,
        params (TestPhase Phase, PhaseEvent Event)[] expected)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var phaseEvents = TestRunProgressQueries.PhaseEvents(received).Select(e => $"{e.Phase}/{e.Event}");
        var events = string.Join(", ", phaseEvents);
        Assert.True(
            TestRunProgressQueries.ReportedInOrder(received, expected),
            $"Expected [{string.Join(", ", expected.Select(e => $"{e.Phase}/{e.Event}"))}] in order, but received: [{events}]");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that <paramref name="phase"/> was reported failed.
    /// </summary>
    public static AssertingThat<ProgressRecorder<TestRunProgress>> ReportedPhaseFailed(
        this AssertingThat<ProgressRecorder<TestRunProgress>> assertingThat,
        TestPhase phase)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var phaseEvents = TestRunProgressQueries.PhaseEvents(received);
        Assert.Contains((phase, PhaseEvent.Failed), phaseEvents);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that, after a first run, a second run with <paramref name="config"/> throws, because the host stopped
    /// in the first run's Teardown, and reports no phase.
    /// </summary>
    public static async Task RunsOnlyOnce(this AssertingThat<OrchestrationFacade> assertingThat, TestConfiguration config)
    {
        var reported = new List<TestRunProgress>();
        var second = await Assert.ThrowsAsync<InvalidOperationException>(() => assertingThat.InstanceToAssert.RunTestAsync(config, reported.Add));
        Assert.Contains("already ran", second.Message, StringComparison.Ordinal);
        Assert.Empty(reported);
    }
}
