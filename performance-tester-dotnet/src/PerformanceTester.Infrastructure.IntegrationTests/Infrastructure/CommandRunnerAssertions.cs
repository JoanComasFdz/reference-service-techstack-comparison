using System.Diagnostics;
using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using Xunit;

namespace PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on <see cref="CommandRunner"/>, running real commands.
/// </summary>
internal static class CommandRunnerAssertions
{
    /// <summary>
    /// Asserts that running <paramref name="fileName"/> with <paramref name="arguments"/> returns what it printed.
    /// </summary>
    public static async Task PrintsWhenRun(
        this AssertingThat<CommandRunner> assertingThat,
        string fileName,
        string arguments,
        string expectedOutput)
    {
        var timeout = TimeSpan.FromSeconds(5);

        var run = await assertingThat.InstanceToAssert.RunAsync(fileName, arguments, timeout);
        var output = run.OrThrow();
        Assert.Equal(expectedOutput, output);
    }

    /// <summary>
    /// Asserts that running <paramref name="fileName"/> with <paramref name="arguments"/> fails with
    /// <paramref name="expectedReason"/> within <paramref name="timeout"/> (and a little more): a failure value, not
    /// an exception.
    /// </summary>
    public static async Task FailsWhenRun(
        this AssertingThat<CommandRunner> assertingThat,
        string fileName,
        string arguments,
        TimeSpan timeout,
        string expectedReason)
    {
        var slack = TimeSpan.FromSeconds(5);
        var stopwatch = Stopwatch.StartNew();

        var run = await assertingThat.InstanceToAssert.RunAsync(fileName, arguments, timeout);
        var failure = Assert.IsType<Result<string, string>.Failure>(run);
        Assert.Contains(expectedReason, failure.Error);
        Assert.True(stopwatch.Elapsed < timeout + slack, $"It took {stopwatch.Elapsed}");
    }
}
