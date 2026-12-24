using JoanComasFdz.AssertingThat;
using Xunit;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on work that must finish without an error.
/// </summary>
public static class CompletionAssertions
{
    /// <summary>
    /// Asserts that the work finishes without throwing.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static async Task<AssertingThat<Task>> CompletesAsync(this AssertingThat<Task> assertingThat)
    {
        var exception = await Record.ExceptionAsync(() => assertingThat.InstanceToAssert);
        Assert.Null(exception);
        return assertingThat;
    }
}
