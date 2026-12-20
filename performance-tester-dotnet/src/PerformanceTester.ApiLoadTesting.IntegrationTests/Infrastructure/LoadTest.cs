using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Fakes;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// The arguments of one <see cref="ApiLoadTester.RunAsync"/> call, except the progress callback and the token.
/// </summary>
public sealed record LoadTest(
    LoadRequest Request,
    LoadDuration Duration,
    VirtualUsers VirtualUsers,
    ConsecutiveFailureLimit FailureLimit,
    DirectoryInfo ScriptDirectory)
{
    /// <summary>
    /// A load test reading from <paramref name="server"/> (<c>GET</c>), writing its script to the default directory.
    /// </summary>
    public static LoadTest Against(FakeReferenceService server, int seconds, int virtualUsers, int failureLimit = 3)
    {
        var time = TimeSpan.FromSeconds(seconds);
        var targetUrl = TargetUrl.Parse(server.BaseUrl).OrThrow();
        var duration = LoadDuration.Parse(time).OrThrow();
        var users = ValueObjects.VirtualUsers.Parse(virtualUsers).OrThrow();
        var limit = ConsecutiveFailureLimit.Parse(failureLimit).OrThrow();
        var read = new LoadRequest.Read(targetUrl);
        return new LoadTest(read, duration, users, limit, ApiLoadTester.DefaultScriptDirectory);
    }

    /// <summary>The same load test, posting events to the server instead of reading from it.</summary>
    public LoadTest Writing() => this with { Request = new LoadRequest.Write(Request.Target) };

    /// <summary>The same load test, writing its script to <paramref name="directory"/>.</summary>
    public LoadTest WritingScriptTo(DirectoryInfo directory) => this with { ScriptDirectory = directory };
}
