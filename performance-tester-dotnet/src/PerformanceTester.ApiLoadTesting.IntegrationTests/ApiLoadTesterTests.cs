using JoanComasFdz.AssertingThat;
using PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;
using PerformanceTester.IntegrationTesting.Fakes;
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
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 5, virtualUsers: 1);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithoutFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WithTenVirtualUsers_ShouldMakeRequests()
    {
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 10);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithAtLeastRequests(loadTest, minimumRequests: 5);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerAnswers_ShouldRecordThroughputSamples()
    {
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 5, virtualUsers: 2);
        await Asserting.That(System.ApiLoadTesting.Tester).RecordsThroughputSamples(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerHasStoredNothingYet_ShouldCountEveryReadAsFailed()
    {
        // A real service answers 404 to a read until it has stored an event.
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 2, virtualUsers: 1, failureLimit: 0);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithEveryRequestFailed(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerFails_ShouldAbortAfterConsecutiveFailures()
    {
        await using var server = new FakeReferenceService();
        server.FailsEveryApiCall();
        server.FailsEveryWrite();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1, failureLimit: 3);
        await Asserting.That(System.ApiLoadTesting.Tester).IsAbortedWithFailedRequests(loadTest, expectedReason: "consecutive failures");
    }

    [Fact]
    public async Task RunAsync_WhenAbortIsDisabled_ShouldCompleteWithFailedRequests()
    {
        await using var server = new FakeReferenceService();
        server.FailsEveryApiCall();
        server.FailsEveryWrite();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1, failureLimit: 0);
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenTheScriptCannotBeWritten_ShouldFail()
    {
        // A directory can't be created under a file.
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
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
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1);
        var progress = new ProgressRecorder<ApiLoadTesterProgress>();
        await Asserting.That(System.ApiLoadTesting.Tester).RunsReportingTo(loadTest, progress);
        await progress.WaitUntilAsync(ApiLoadTesterProgressQueries.HasFinished, TimeSpan.FromSeconds(5));
        Asserting.That(progress).ReportedTheRunInOrder();
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_ShouldStopK6AndThrow()
    {
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await Asserting.That(System.ApiLoadTesting.Tester).ThrowsOperationCanceledWhenCancelled(loadTest, cancellation.Token);
        await Asserting.That(server).ReceivesNoMoreRequests();
    }

    [Fact]
    public async Task RunAsync_WhenWritingAndTheServerStoresEvents_ShouldCompleteWithoutFailedRequests()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 2).Writing();
        await Asserting.That(System.ApiLoadTesting.Tester).CompletesWithoutFailedRequests(loadTest);
    }

    [Fact]
    public async Task RunAsync_WhenWritingAndTheServerAnswersWithoutAnId_ShouldAbortAfterConsecutiveFailures()
    {
        await using var server = new FakeReferenceService();
        server.AnswersWritesWithoutAnId();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 30, virtualUsers: 1, failureLimit: 3).Writing();
        await Asserting.That(System.ApiLoadTesting.Tester).IsAbortedWithFailedRequests(loadTest, expectedReason: "consecutive failures");
    }

    [Fact]
    public async Task RunAsync_WhenTheServerFailsSomeReads_ShouldCountTheReadsAndFailuresTheServerCounted()
    {
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        server.FailsEveryNthApiCall(4);
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 2, failureLimit: 0);
        await Asserting.That(System.ApiLoadTesting.Tester).CountsTheReadsTheServerReceived(loadTest, server);
    }

    [Fact]
    public async Task RunAsync_WhenWriting_ShouldCountTheWritesTheServerConfirmed()
    {
        await using var server = new FakeReferenceService();
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 2).Writing();
        await Asserting.That(System.ApiLoadTesting.Tester).CountsTheWritesTheServerConfirmed(loadTest, server);
    }

    [Fact]
    public async Task RunAsync_WhenEveryFiftiethReadIsSlow_ShouldPutP99AmongTheSlowReadsAndP95AmongTheFastOnes()
    {
        // A known tail: 2 % of the reads take 50 ms more, the rest answer at once. With one client, P99 (the slowest
        // 1 %) must be a slow read and P95 a fast one; a percentile computed over the wrong set, or ranked wrong, isn't.
        var extra = TimeSpan.FromMilliseconds(50);
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        server.TakesLongerEveryNthRead(50, extra);
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1);
        await Asserting.That(System.ApiLoadTesting.Tester).PutsThePercentilesOnEachSideOfTheSlowReads(loadTest, extra, slowShare: 0.02);
    }

    [Fact]
    public async Task RunAsync_WhenEveryTenthReadIsSlow_ShouldPutP95AndP99AmongTheSlowReads()
    {
        // 10 % of the reads are slow: both P95 and P99 fall among them.
        var extra = TimeSpan.FromMilliseconds(50);
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        server.TakesLongerEveryNthRead(10, extra);
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1);
        await Asserting.That(System.ApiLoadTesting.Tester).PutsThePercentilesOnEachSideOfTheSlowReads(loadTest, extra, slowShare: 0.1);
    }

    [Fact]
    public async Task RunAsync_WhenTheServerTakesToAnswer_ShouldMeasureAtLeastItsDelay()
    {
        var delay = TimeSpan.FromMilliseconds(20);
        await using var server = new FakeReferenceService();
        server.HasStoredAnEvent();
        server.TakesToAnswerReads(delay);
        await server.IsRunningAsync();
        var loadTest = LoadTest.Against(server, seconds: 3, virtualUsers: 1);
        await Asserting.That(System.ApiLoadTesting.Tester).MeasuresAtLeastTheServerDelay(loadTest, delay, overhead: TimeSpan.FromMilliseconds(20));
    }
}
