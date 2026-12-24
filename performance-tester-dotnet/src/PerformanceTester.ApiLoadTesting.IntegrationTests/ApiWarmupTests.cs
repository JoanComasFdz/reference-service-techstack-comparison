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
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var url = ParseUrl(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CallsWithoutFailures(request, count: 5, server);
    }

    [Fact]
    public async Task CallAsync_WhenTheServerHasStoredNothingYet_ShouldCountEveryReadAsFailed()
    {
        // A real service answers 404 to a read until it has stored an event: answered, so the batch doesn't fail.
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = ParseUrl(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CountsEveryCallAsFailed(request, count: 3);
    }

    [Fact]
    public async Task CallAsync_WhenTheServerStoresWrites_ShouldCallItEveryTimeWithoutFailures()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = ParseUrl(server.BaseUrl);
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
        var url = ParseUrl(server.BaseUrl);
        var request = new LoadRequest.Write(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CountsEveryCallAsFailed(request, count: 3);
    }

    [Fact]
    public async Task CallAsync_WhenNothingListens_ShouldCountEveryCallAsFailed()
    {
        var url = ParseUrl("http://localhost:9014/");
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).CountsEveryCallAsFailed(request, count: 2);
    }

    [Fact]
    public async Task CallAsync_WhenNothingListensForTooManyCallsInARow_ShouldFailTheBatch()
    {
        var url = ParseUrl("http://localhost:9014/");
        var request = new LoadRequest.Read(url);
        var count = ApiWarmup.MaxUnansweredInARow + 5;
        await Asserting.That(System.ApiLoadTesting.Warmup).FailsAfterTooManyUnansweredCalls(request, count);
    }

    [Fact]
    public async Task CallAsync_WhenTheServerHangs_ShouldTimeOutEachCallAndFailTheBatch()
    {
        // Each call gives up after ApiWarmup.CallTimeout (2 s), so the batch fails after about 20 s, not count × 100 s.
        await using var server = new FakeReferenceService();
        server.HangsOnReads();
        await server.IsRunningAsync();
        var url = ParseUrl(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        var count = ApiWarmup.MaxUnansweredInARow + 5;
        await Asserting.That(System.ApiLoadTesting.Warmup).FailsAfterTooManyUnansweredCalls(request, count);
        Asserting.That(server).ReceivedRequests(ApiWarmup.MaxUnansweredInARow);
    }

    [Fact]
    public async Task CallAsync_WhenCancelled_ShouldThrow()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var url = ParseUrl(server.BaseUrl);
        var request = new LoadRequest.Read(url);
        await Asserting.That(System.ApiLoadTesting.Warmup).ThrowsWhenCancelled(request);
    }

    private static TargetUrl ParseUrl(string value) => TargetUrl.Parse(value).OrThrow();
}
