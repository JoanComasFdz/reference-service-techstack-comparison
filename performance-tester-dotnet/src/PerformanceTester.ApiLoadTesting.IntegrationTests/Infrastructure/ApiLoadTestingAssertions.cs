using JoanComasFdz.AssertingThat;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Fakes;
using PerformanceTester.IntegrationTesting.Progress;

namespace PerformanceTester.ApiLoadTesting.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for ApiLoadTesting integration tests: each runs a load test and checks its result.
/// </summary>
public static class ApiLoadTestingAssertions
{
    private static Task<Result<ApiLoadTestResult, string>> RunAsync(
        ApiLoadTester tester,
        LoadTest loadTest,
        Action<ApiLoadTesterProgress> reportProgress,
        CancellationToken cancellationToken = default) =>
        tester.RunAsync(
            loadTest.Request,
            loadTest.Duration,
            loadTest.VirtualUsers,
            loadTest.FailureLimit,
            loadTest.ScriptDirectory,
            reportProgress,
            cancellationToken);

    private static async Task<ApiLoadTestResult> SucceedsAsync(ApiLoadTester tester, LoadTest loadTest, Action<ApiLoadTesterProgress> reportProgress)
    {
        var run = await RunAsync(tester, loadTest, reportProgress);
        var success = Assert.IsType<Result<ApiLoadTestResult, string>.Success>(run);
        return success.Value;
    }

    private static readonly TimeSpan InFlightRequestAllowance = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Asserts that the load test runs for its whole duration (its requests, from the first to the last, span nearly all of it, without k6's start-up and shutdown), makes requests and none fails, with plausible metrics, and every line of k6's output was read.
    /// </summary>
    public static async Task CompletesWithoutFailedRequests(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        Assert.IsType<ApiLoadTestOutcome.Completed>(result.Outcome);
        Assert.True(result.TotalRequests > 0, "Expected requests to be made");
        Assert.Equal(RequestCount.Zero, result.FailedRequests);
        // k6's console output, written to the same stream as the data, cut a line about once a second.
        Assert.Equal(LineCount.Zero, result.UnreadableLines);
        var nearlyAll = loadTest.Duration.Value * 0.9;
        // k6 lets the request in flight when the duration ends finish, so the last one can end a few ms past it.
        var plusTheLastRequest = loadTest.Duration.Value + InFlightRequestAllowance;
        Assert.True(
            result.TotalDuration >= nearlyAll && result.TotalDuration <= plusTheLastRequest,
            $"Expected the requests to span nearly all of the {loadTest.Duration}, and no more, but they spanned {result.TotalDuration}");
        Assert.True(result.AverageRequestDurationMs > 0, $"Expected a positive average, got {result.AverageRequestDurationMs}");
        Assert.True(result.P99RequestDurationMs >= result.P95RequestDurationMs, "P99 cannot be lower than P95");
        Assert.True(result.RequestsPerSecond > 0, $"Expected a positive rate, got {result.RequestsPerSecond}");
    }

    /// <summary>
    /// Asserts that the load test counts the reads <paramref name="server"/> received and the ones it failed: as many,
    /// or fewer by at most one per virtual user (a read still in flight when k6 stops isn't counted by k6, nor its failure).
    /// </summary>
    public static async Task CountsTheReadsTheServerReceived(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        FakeReferenceService server)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var inFlight = loadTest.VirtualUsers.Value;
        Assert.True(result.FailedRequests > 0, "Expected the server to fail some reads");
        Assert.InRange(server.ReadsReceived, result.TotalRequests.Value, result.TotalRequests.Value + inFlight);
        Assert.InRange(server.ReadsFailed, result.FailedRequests.Value, result.FailedRequests.Value + inFlight);
    }

    /// <summary>
    /// Asserts that the load test counts as successful the writes <paramref name="server"/> confirmed: as many, or fewer
    /// by at most one per virtual user (in flight when k6 stopped), and none failed.
    /// </summary>
    public static async Task CountsTheWritesTheServerConfirmed(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        FakeReferenceService server)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var inFlight = loadTest.VirtualUsers.Value;
        var successful = result.TotalRequests.Value - result.FailedRequests.Value;
        Assert.Equal(RequestCount.Zero, result.FailedRequests);
        Assert.InRange(server.WritesConfirmed, successful, successful + inFlight);
    }

    /// <summary>
    /// Asserts that the response times k6 measured are at least <paramref name="serverDelay"/>, the time the server
    /// waited before each answer, and no more than <paramref name="overhead"/> above it on average.
    /// </summary>
    public static async Task MeasuresAtLeastTheServerDelay(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        TimeSpan serverDelay,
        TimeSpan overhead)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var delayMs = serverDelay.TotalMilliseconds;
        var mostMs = delayMs + overhead.TotalMilliseconds;
        Assert.InRange(result.AverageRequestDurationMs.Value, delayMs, mostMs);
        Assert.True(result.P95RequestDurationMs.Value >= delayMs, $"Expected p95 of at least {delayMs} ms, got {result.P95RequestDurationMs}");
    }

    /// <summary>
    /// Asserts that the percentiles k6 measured fall on the side of the slow reads they should: of P95 and P99, each one
    /// above 1 − <paramref name="slowShare"/> is at least <paramref name="extra"/> (a slow read) and each one below it is
    /// under it (a fast one). Every percentile's margin is known with this many requests.
    /// </summary>
    public static async Task PutsThePercentilesOnEachSideOfTheSlowReads(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        TimeSpan extra,
        double slowShare)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var extraMs = extra.TotalMilliseconds;
        var fastest = 1 - slowShare;
        (string Name, double Percentile, double Ms)[] percentiles =
        [
            ("P95", 0.95, result.P95RequestDurationMs.Value),
            ("P99", 0.99, result.P99RequestDurationMs.Value),
        ];
        Assert.True(result.TotalRequests.Value >= 500, $"Expected enough reads for a tail of {slowShare:P0}, got {result.TotalRequests}");
        foreach (var (name, percentile, ms) in percentiles)
        {
            var amongTheSlow = percentile > fastest;
            var onTheRightSide = amongTheSlow ? ms >= extraMs : ms < extraMs;
            var side = amongTheSlow ? "at least" : "under";
            Assert.True(onTheRightSide, $"Expected {name} {side} {extraMs} ms with {slowShare:P0} of the reads slow, got {ms} ms");
        }

        Assert.IsType<Option<ResponseTimeMs>.Some>(result.P95MarginMs);
        Assert.IsType<Option<ResponseTimeMs>.Some>(result.P99MarginMs);
    }

    /// <summary>
    /// Asserts that the load test completes with at least <paramref name="minimumRequests"/> requests.
    /// </summary>
    public static async Task CompletesWithAtLeastRequests(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest, int minimumRequests)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        Assert.IsType<ApiLoadTestOutcome.Completed>(result.Outcome);
        Assert.True(result.TotalRequests >= minimumRequests, $"Expected at least {minimumRequests} requests, but found {result.TotalRequests}");
    }

    /// <summary>
    /// Asserts that the load test records throughput samples whose rates were calculated (some above zero) and whose
    /// average is within 50% of the overall rate.
    /// </summary>
    public static async Task RecordsThroughputSamples(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        Assert.NotEmpty(result.ThroughputSamples);
        Assert.Contains(result.ThroughputSamples, sample => sample.RequestsPerSecond > 0);
        var averageSampleRate = result.ThroughputSamples.Average(sample => sample.RequestsPerSecond.Value);
        var lowerBound = result.RequestsPerSecond.Value * 0.5;
        var upperBound = result.RequestsPerSecond.Value * 1.5;
        Assert.True(
            averageSampleRate >= lowerBound && averageSampleRate <= upperBound,
            $"Average sample rate ({averageSampleRate:F2}) should be within 50% of the overall rate ({result.RequestsPerSecond.Value:F2})");
    }

    /// <summary>
    /// Asserts that the load test is aborted, with failed requests and a reason containing <paramref name="expectedReason"/>.
    /// </summary>
    public static async Task IsAbortedWithFailedRequests(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest, string expectedReason)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var aborted = Assert.IsType<ApiLoadTestOutcome.Aborted>(result.Outcome);
        Assert.Contains(expectedReason, aborted.Reason, StringComparison.OrdinalIgnoreCase);
        Assert.True(result.FailedRequests > 0, "Expected failed requests");
        Assert.True(result.TotalDuration < loadTest.Duration.Value, $"Expected the abort to end the test before {loadTest.Duration}, but it ran {result.TotalDuration}");
    }

    /// <summary>
    /// Asserts that the load test runs for its whole duration although requests fail.
    /// </summary>
    public static async Task CompletesWithFailedRequests(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        Assert.IsType<ApiLoadTestOutcome.Completed>(result.Outcome);
        Assert.True(result.FailedRequests > 0, "Expected failed requests");
    }

    /// <summary>
    /// Asserts that the load test runs for its whole duration and that every request it made failed.
    /// </summary>
    public static async Task CompletesWithEveryRequestFailed(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest)
    {
        var result = await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        Assert.IsType<ApiLoadTestOutcome.Completed>(result.Outcome);
        Assert.True(result.TotalRequests > 0, "Expected requests");
        Assert.Equal(result.TotalRequests, result.FailedRequests);
    }

    /// <summary>
    /// Asserts that the load test fails with a reason containing <paramref name="expectedReason"/>.
    /// </summary>
    public static async Task FailsWith(this AssertingThat<ApiLoadTester> assertingThat, LoadTest loadTest, string expectedReason)
    {
        var run = await RunAsync(assertingThat.InstanceToAssert, loadTest, _ => { });
        var failure = Assert.IsType<Result<ApiLoadTestResult, string>.Failure>(run);
        Assert.Contains(expectedReason, failure.Error);
    }

    /// <summary>
    /// Runs the load test, reporting to <paramref name="recorder"/>.
    /// </summary>
    public static async Task RunsReportingTo(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        ProgressRecorder<ApiLoadTesterProgress> recorder) =>
        await SucceedsAsync(assertingThat.InstanceToAssert, loadTest, recorder.Report);

    /// <summary>
    /// Asserts that the load test, cancelled with <paramref name="cancellationToken"/> while it runs, throws
    /// <see cref="OperationCanceledException"/> before its duration is over.
    /// </summary>
    public static async Task ThrowsOperationCanceledWhenCancelled(
        this AssertingThat<ApiLoadTester> assertingThat,
        LoadTest loadTest,
        CancellationToken cancellationToken)
    {
        var started = DateTimeOffset.UtcNow;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(assertingThat.InstanceToAssert, loadTest, _ => { }, cancellationToken));
        var elapsed = DateTimeOffset.UtcNow - started;
        Assert.True(elapsed < loadTest.Duration.Value, $"Expected the run to stop before {loadTest.Duration}, but it took {elapsed}");
    }

    /// <summary>
    /// Asserts that the progress went: TestStarted, at least one RequestsCounted, then TestFinished with requests.
    /// </summary>
    public static AssertingThat<ProgressRecorder<ApiLoadTesterProgress>> ReportedTheRunInOrder(
        this AssertingThat<ProgressRecorder<ApiLoadTesterProgress>> assertingThat)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var types = received.Select(progress => progress.GetType().Name);
        var names = string.Join(", ", types);
        Assert.True(received.Count >= 3, $"Expected at least three events, but received: {names}");
        Assert.IsType<ApiLoadTesterProgress.TestStarted>(received[0]);
        Assert.IsType<ApiLoadTesterProgress.RequestsCounted>(received[1]);
        var finished = Assert.IsType<ApiLoadTesterProgress.TestFinished>(received[^1]);
        Assert.True(finished.Requests.Value > 0, "Expected requests to be counted");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that <paramref name="server"/> receives no more requests: k6 was stopped, so it closed every
    /// connection it held. A k6 still running keeps its connections alive and the wait times out.
    /// </summary>
    public static async Task ReceivesNoMoreRequests(this AssertingThat<FakeReferenceService> assertingThat)
    {
        Assert.True(assertingThat.InstanceToAssert.RequestsReceived > 0, "Expected k6 to send requests before it was stopped");
        await assertingThat.InstanceToAssert.Connections.WaitUntilAsync(AreAllClosed, TimeSpan.FromSeconds(10));
    }

    private static bool AreAllClosed(IReadOnlyList<ConnectionEvent> received)
    {
        var opened = received.Count(connection => connection == ConnectionEvent.Opened);
        var closed = received.Count(connection => connection == ConnectionEvent.Closed);
        return opened > 0 && opened == closed;
    }
}
