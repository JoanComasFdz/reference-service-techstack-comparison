using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Fakes;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertion extensions for <see cref="ApiWarmup"/>: each makes the warmup calls and checks what they counted.
/// </summary>
public static class ApiWarmupAssertions
{
    /// <summary>
    /// Asserts that <paramref name="count"/> calls of <paramref name="request"/> all succeed and all reach
    /// <paramref name="server"/>.
    /// </summary>
    public static async Task CallsWithoutFailures(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request, int count, FakeReferenceService server)
    {
        var called = await assertingThat.InstanceToAssert.CallAsync(request, count, CancellationToken.None);
        var failed = Assert.IsType<Result<int, string>.Success>(called);
        Assert.Equal(0, failed.Value);
        Assert.Equal(count, server.RequestsReceived);
    }

    /// <summary>
    /// Asserts that <paramref name="count"/> calls of <paramref name="request"/> are all counted as failed, without
    /// failing the batch or throwing.
    /// </summary>
    public static async Task CountsEveryCallAsFailed(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request, int count)
    {
        var called = await assertingThat.InstanceToAssert.CallAsync(request, count, CancellationToken.None);
        var failed = Assert.IsType<Result<int, string>.Success>(called);
        Assert.Equal(count, failed.Value);
    }

    /// <summary>
    /// Asserts that a batch of <paramref name="count"/> calls of <paramref name="request"/> fails once
    /// <see cref="ApiWarmup.MaxUnansweredInARow"/> calls in a row got no answer, without sending the rest, and returns
    /// the failure's reason.
    /// </summary>
    public static async Task<string> FailsAfterTooManyUnansweredCalls(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request, int count)
    {
        var called = await assertingThat.InstanceToAssert.CallAsync(request, count, CancellationToken.None);
        var failure = Assert.IsType<Result<int, string>.Failure>(called);
        Assert.Contains($"{ApiWarmup.MaxUnansweredInARow} ", failure.Error, StringComparison.Ordinal);
        Assert.Contains("no answer", failure.Error, StringComparison.Ordinal);
        return failure.Error;
    }

    /// <summary>Asserts that calling with a cancelled token throws instead of counting the calls as failed.</summary>
    public static async Task ThrowsWhenCancelled(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request)
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => assertingThat.InstanceToAssert.CallAsync(request, 2, cancelled.Token));
    }
}
