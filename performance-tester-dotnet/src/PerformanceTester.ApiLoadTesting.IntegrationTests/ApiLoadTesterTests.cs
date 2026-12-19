using JoanComasFdz.AssertingThat;
using PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit.Abstractions;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests;

/// <summary>
/// Integration tests for <see cref="ApiLoadTester"/>, running the real k6 against a local HTTP server. k6 must be
/// installed. Each test's server has its own port, so test classes can run in parallel.
/// </summary>
public sealed class ApiLoadTesterTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task RunAsync_WhenTheServerAnswers_ShouldCompleteWithoutFailedRequests()
    {
        using var server = new TestHttpServer(port: 9001);
        var loadTest = LoadTest.Against(server, seconds: 5, virtualUsers: 1);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithoutFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WithTenVirtualUsers_ShouldMakeRequests()
    {
        using var server = new TestHttpServer(port: 9002);
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 10);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithAtLeastRequests(loadTest, minimumRequests: 5);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerAnswers_ShouldRecordThroughputSamples()
    {
        using var server = new TestHttpServer(port: 9003);
        var loadTest = LoadTest.Against(server, seconds: 5, virtualUsers: 2);
        await Asserting.That(System.ApiLoadTesting.Tester).RecordsThroughputSamples(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerFails_ShouldAbortAfterConsecutiveFailures()
    {
        using var server = new TestHttpServer(port: 9004, alwaysFail: true);
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1, failureLimit: 3);
        await Asserting.That(System.ApiLoadTesting.Tester).IsAbortedWithFailedRequests(loadTest, expectedReason: "consecutive failures");
    }

    [Fact]
    public async Task RunAsync_WhenAbortIsDisabled_ShouldCompleteWithFailedRequests()
    {
        using var server = new TestHttpServer(port: 9005, alwaysFail: true);
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1, failureLimit: 0);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenTheScriptCannotBeWritten_ShouldFail()
    {
        // A directory can't be created under a file.
        using var server = new TestHttpServer(port: 9006);
        var file = Path.GetTempFileName();
        var underAFile = Path.Combine(file, "k6");
        var directory = new DirectoryInfo(underAFile);
        var loadTest = LoadTest.Against(server, seconds: 1, virtualUsers: 1).WritingScriptTo(directory);
        await Asserting.That(System.ApiLoadTesting.Tester).FailsWith(loadTest, expectedReason: "Couldn't write the k6 script");
        File.Delete(file);
    }

    [Fact]
    public async Task RunAsync_ShouldReportTheRunInOrder()
    {
        using var server = new TestHttpServer(port: 9007);
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1);
        var progress = new ProgressRecorder<ApiLoadTesterProgress>();
        await Asserting.That(System.ApiLoadTesting.Tester).RunsReportingTo(loadTest, progress);
        await progress.WaitUntilAsync(ApiLoadTesterProgressQueries.HasFinished, TimeSpan.FromSeconds(5));
        Asserting.That(progress).ReportedTheRunInOrder();
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_ShouldStopK6AndThrow()
    {
        using var server = new TestHttpServer(port: 9008);
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await Asserting.That(System.ApiLoadTesting.Tester).ThrowsOperationCanceledWhenCancelled(loadTest, cancellation.Token);
        await Asserting.That(server).ReceivesNoMoreRequests();
    }

    [Fact]
    public async Task RunAsync_WhenWritingAndTheServerStoresEvents_ShouldCompleteWithoutFailedRequests()
    {
        using var server = new TestHttpServer(port: 9009);
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 2).Writing();
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithoutFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenWritingAndTheServerAnswersWithoutAnId_ShouldAbortAfterConsecutiveFailures()
    {
        using var server = new TestHttpServer(port: 9010, alwaysFail: false, postsWithoutId: true);
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1, failureLimit: 3).Writing();
        await Asserting.That(System.ApiLoadTesting.Tester).IsAbortedWithFailedRequests(loadTest, expectedReason: "consecutive failures");
    }
}
