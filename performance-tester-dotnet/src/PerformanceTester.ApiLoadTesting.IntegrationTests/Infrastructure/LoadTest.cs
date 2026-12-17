using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// The arguments of one <see cref="ApiLoadTester.RunAsync"/> call, except the progress callback and the token.
/// </summary>
public sealed record LoadTest(
    TargetUrl TargetUrl,
    LoadDuration Duration,
    VirtualUsers VirtualUsers,
    ConsecutiveFailureLimit FailureLimit,
    DirectoryInfo ScriptDirectory)
{
    /// <summary>
    /// A load test against <paramref name="server"/>, writing its script to the default directory.
    /// </summary>
    public static LoadTest Against(TestHttpServer server, int seconds, int virtualUsers, int failureLimit = 3)
    {
        var time = TimeSpan.FromSeconds(seconds);
        var targetUrl = TargetUrl.Parse(server.BaseUrl).OrThrow();
        var duration = LoadDuration.Parse(time).OrThrow();
        var users = ValueObjects.VirtualUsers.Parse(virtualUsers).OrThrow();
        var limit = ConsecutiveFailureLimit.Parse(failureLimit).OrThrow();
        return new LoadTest(targetUrl, duration, users, limit, ApiLoadTester.DefaultScriptDirectory);
    }

    /// <summary>The same load test, writing its script to <paramref name="directory"/>.</summary>
    public LoadTest WritingScriptTo(DirectoryInfo directory) => this with { ScriptDirectory = directory };
}
