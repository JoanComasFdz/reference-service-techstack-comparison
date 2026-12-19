using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on a test run: the task <c>RunTestAsync</c> returns.
/// </summary>
public static class TestRunAssertions
{
    /// <summary>
    /// Asserts that the run succeeds, and returns its report for the assertions that follow.
    /// </summary>
    public static async Task<TestReport> Succeeds(
        this AssertingThat<Task<Result<TestReport, TestRunError>>> assertingThat)
    {
        var result = await assertingThat.InstanceToAssert;
        var failureMessage = result.IsFailure ? result.FailureError.Message : string.Empty;
        Assert.True(result.IsSuccess, $"Expected the run to succeed, but it failed: {failureMessage}");
        return result.SuccessValue;
    }

    /// <summary>
    /// Asserts that the run fails in <paramref name="expectedPhase"/>, and returns its error for the assertions that follow.
    /// </summary>
    public static async Task<TestRunError> FailsIn(
        this AssertingThat<Task<Result<TestReport, TestRunError>>> assertingThat,
        TestPhase expectedPhase)
    {
        var result = await assertingThat.InstanceToAssert;
        Assert.True(result.IsFailure, $"Expected the run to fail in {expectedPhase}, but it succeeded");
        Assert.Equal(expectedPhase, result.FailureError.Phase);
        return result.FailureError;
    }

    /// <summary>
    /// Asserts that the run fails, in any phase, and returns its error for the assertions that follow.
    /// </summary>
    public static async Task<TestRunError> Fails(
        this AssertingThat<Task<Result<TestReport, TestRunError>>> assertingThat)
    {
        var result = await assertingThat.InstanceToAssert;
        Assert.True(result.IsFailure, "Expected the run to fail, but it succeeded");
        return result.FailureError;
    }

    /// <summary>
    /// Asserts that the run stops by throwing <see cref="OperationCanceledException"/> (or a subclass, such as
    /// <see cref="TaskCanceledException"/>, depending on which component sees the cancellation first).
    /// </summary>
    public static async Task IsCancelled(
        this AssertingThat<Task<Result<TestReport, TestRunError>>> assertingThat)
    {
        var run = assertingThat.InstanceToAssert;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
    }
}
