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
        var phaseEvents = TestRunProgressQueries.ListPhaseEvents(received).Select(e => $"{e.Phase}/{e.Event}");
        var events = string.Join(", ", phaseEvents);
        Assert.True(
            TestRunProgressQueries.HasReportedInOrder(received, expected),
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
        var phaseEvents = TestRunProgressQueries.ListPhaseEvents(received);
        Assert.Contains((phase, PhaseEvent.Failed), phaseEvents);
        return assertingThat;
    }
}
