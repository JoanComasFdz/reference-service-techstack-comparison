using JoanComasFdz.AssertingThat;
using Xunit;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on work that was cancelled.
/// </summary>
public static class CancellationAssertions
{
    /// <summary>
    /// Asserts that the work ends by throwing <see cref="OperationCanceledException"/> (or a subclass).
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static async Task<AssertingThat<Task>> IsCancelledAsync(this AssertingThat<Task> assertingThat)
    {
        var exception = await Record.ExceptionAsync(() => assertingThat.InstanceToAssert);
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
        return assertingThat;
    }
}
