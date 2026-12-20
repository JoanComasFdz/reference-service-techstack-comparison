using JoanComasFdz.AssertingThat;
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
        var failed = await assertingThat.InstanceToAssert.CallAsync(request, count, CancellationToken.None);
        Assert.Equal(0, failed);
        Assert.Equal(count, server.RequestsReceived);
    }

    /// <summary>
    /// Asserts that <paramref name="count"/> calls of <paramref name="request"/> are all counted as failed, without
    /// throwing.
    /// </summary>
    public static async Task CountsEveryCallAsFailed(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request, int count)
    {
        var failed = await assertingThat.InstanceToAssert.CallAsync(request, count, CancellationToken.None);
        Assert.Equal(count, failed);
    }

    /// <summary>Asserts that calling with a cancelled token throws instead of counting the calls as failed.</summary>
    public static async Task ThrowsWhenCancelled(this AssertingThat<ApiWarmup> assertingThat, LoadRequest request)
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => assertingThat.InstanceToAssert.CallAsync(request, 2, cancelled.Token));
    }
}
