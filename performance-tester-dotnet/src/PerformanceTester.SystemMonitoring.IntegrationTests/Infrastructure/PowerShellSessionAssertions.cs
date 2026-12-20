using System.Diagnostics;
using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;
using Xunit;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on a <see cref="PowerShellSession"/>.
/// </summary>
internal static class PowerShellSessionAssertions
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Asserts that the next question, to PowerShell at <paramref name="powerShellPath"/>, gets <paramref name="expected"/>.</summary>
    public static async Task<AssertingThat<PowerShellSession>> Answers(
        this AssertingThat<PowerShellSession> assertingThat,
        string powerShellPath,
        string expected)
    {
        var answer = await assertingThat.InstanceToAssert.AskAsync(powerShellPath, Timeout, CancellationToken.None);
        var success = Assert.IsType<Result<string, string>.Success>(answer);
        Assert.Equal(expected, success.Value);
        return assertingThat;
    }

    /// <summary>Asserts that the next answer starts with <paramref name="expectedStart"/>.</summary>
    public static async Task<AssertingThat<PowerShellSession>> AnswersStartingWith(
        this AssertingThat<PowerShellSession> assertingThat,
        string powerShellPath,
        string expectedStart)
    {
        var answer = await assertingThat.InstanceToAssert.AskAsync(powerShellPath, Timeout, CancellationToken.None);
        var success = Assert.IsType<Result<string, string>.Success>(answer);
        Assert.StartsWith(expectedStart, success.Value, StringComparison.Ordinal);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the next question fails with a reason containing <paramref name="expectedReason"/>, within
    /// <paramref name="timeout"/> and a few seconds.
    /// </summary>
    public static async Task<AssertingThat<PowerShellSession>> FailsToAnswer(
        this AssertingThat<PowerShellSession> assertingThat,
        string powerShellPath,
        TimeSpan timeout,
        string expectedReason)
    {
        var slack = TimeSpan.FromSeconds(10);
        var stopwatch = Stopwatch.StartNew();

        var answer = await assertingThat.InstanceToAssert.AskAsync(powerShellPath, timeout, CancellationToken.None);
        var failure = Assert.IsType<Result<string, string>.Failure>(answer);
        Assert.Contains(expectedReason, failure.Error, StringComparison.Ordinal);
        Assert.True(stopwatch.Elapsed < timeout + slack, $"It took {stopwatch.Elapsed}");
        return assertingThat;
    }
}
