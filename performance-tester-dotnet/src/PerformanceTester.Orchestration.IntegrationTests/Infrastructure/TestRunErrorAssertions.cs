using JoanComasFdz.AssertingThat;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the error a failed test run returns.
/// </summary>
public static class TestRunErrorAssertions
{
    /// <summary>
    /// Asserts that the error message contains <paramref name="expected"/>, case-sensitive.
    /// </summary>
    public static AssertingThat<TestRunError> Mentions(
        this AssertingThat<TestRunError> assertingThat,
        string expected)
    {
        Assert.Contains(expected, assertingThat.InstanceToAssert.Message);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the error message starts with <paramref name="expected"/>.
    /// </summary>
    public static AssertingThat<TestRunError> StartsWith(
        this AssertingThat<TestRunError> assertingThat,
        string expected)
    {
        Assert.StartsWith(expected, assertingThat.InstanceToAssert.Message);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the error message contains at least one of <paramref name="candidates"/>, ignoring case.
    /// </summary>
    public static AssertingThat<TestRunError> MentionsAnyOf(
        this AssertingThat<TestRunError> assertingThat,
        params string[] candidates)
    {
        var message = assertingThat.InstanceToAssert.Message;
        Assert.True(
            candidates.Any(candidate => message.Contains(candidate, StringComparison.OrdinalIgnoreCase)),
            $"Expected the failure to mention any of [{string.Join(", ", candidates)}], but it says: {message}");
        return assertingThat;
    }
}
