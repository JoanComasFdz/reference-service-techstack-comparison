using JoanComasFdz.AssertingThat;
using PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Fakes;
using Xunit.Abstractions;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests;

/// <summary>
/// Integration tests for <see cref="ApiWarmup"/> against a local HTTP server. Each test's server has its own port.
/// </summary>
public sealed class ApiWarmupTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task CallAsync_WhenTheServerAnswersReads_ShouldCallItEveryTimeWithoutFailures()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = Url(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CallsWithoutFailures(request, count: 5, server);
    }

    [Fact]
    public async Task CallAsync_WhenTheServerStoresWrites_ShouldCallItEveryTimeWithoutFailures()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = Url(server.BaseUrl);
        var request = new LoadRequest.Write(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CallsWithoutFailures(request, count: 5, server);
    }

    [Fact]
    public async Task CallAsync_WhenTheServerFails_ShouldCountEveryCallAsFailed()
    {
        await using var server = new FakeReferenceService();
        server.FailsEveryApiCall();
        server.FailsEveryWrite();
        await server.IsRunningAsync();
        var url = Url(server.BaseUrl);
        var request = new LoadRequest.Write(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CountsEveryCallAsFailed(request, count: 3);
    }

    [Fact]
    public async Task CallAsync_WhenNothingListens_ShouldCountEveryCallAsFailed()
    {
        var url = Url("http://localhost:9014/");
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CountsEveryCallAsFailed(request, count: 2);
    }

    [Fact]
    public async Task CallAsync_WhenCancelled_ShouldThrow()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = Url(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).ThrowsWhenCancelled(request);
    }

    private static TargetUrl Url(string value) => TargetUrl.Parse(value).OrThrow();
}
