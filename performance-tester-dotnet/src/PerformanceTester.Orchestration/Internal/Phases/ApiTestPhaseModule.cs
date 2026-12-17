using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;
using Serilog.Context;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.Internal.ApiTestPhaseModule.Output, string>;

namespace PerformanceTester.Orchestration.Internal;

/// <summary>
/// Phase 2: Measured HTTP API load test using k6.
/// </summary>
internal static class ApiTestPhaseModule
{
    // -- Delegate definitions (what I need) ----------------------------------------

    /// <summary>
    /// Executes an HTTP API load test using k6 and returns aggregated results.
    /// </summary>
    public delegate Task<Result<ApiLoadTestResult, string>> StartApiLoadTestDelegate(
        ServiceUrl targetUrl,
        ApiDuration duration,
        WorkerCount virtualWorkers,
        MaxConsecutiveFailures maxConsecutiveFailures,
        ResultsOutputFolder resultsFolder);

    // -- Output (what I produce) --------------------------------------------------

    /// <summary>
    /// Success output of the API test phase.
    /// </summary>
    public sealed record Output(
        ApiLoadTestResult ApiLoadTestResult,
        DateTime StartTime,
        DateTime EndTime);

    // -- Dependencies record (bundle of what I need) ------------------------------

    /// <summary>
    /// Pre-bound dependencies for the API test phase.
    /// </summary>
    public record Dependencies(StartApiLoadTestDelegate StartApiLoadTest);

    // -- Factory (how to build what I need from DI) --------------------------------

    /// <summary>
    /// Resolves DI services and composes phase-level delegates into a <see cref="Dependencies"/> bundle.
    /// </summary>
    public static Dependencies BuildDependencies(
        IServiceProvider services,
        ReportPhaseProgressDelegate reportProgress,
        CancellationToken ct)
    {
        var apiLoadTester = services.GetRequiredService<ApiLoadTester>();
        return new Dependencies(
            StartApiLoadTest: (url, duration, vus, maxFail, dir) =>
                StartApiLoadTestAsync(apiLoadTester, url, duration, vus, maxFail, dir, reportProgress, ct));
    }

    /// <summary>
    /// Converts the configuration to the slice's value objects, then runs the load test. A value the slice rejects
    /// (an API duration of 0s) fails the phase.
    /// </summary>
    private static async Task<Result<ApiLoadTestResult, string>> StartApiLoadTestAsync(
        ApiLoadTester apiLoadTester,
        ServiceUrl url,
        ApiDuration duration,
        WorkerCount workers,
        MaxConsecutiveFailures maxFailures,
        ResultsOutputFolder resultsFolder,
        ReportPhaseProgressDelegate reportProgress,
        CancellationToken ct)
    {
        var settings = from targetUrl in TargetUrl.Parse(url.Value)
                       from loadDuration in LoadDuration.Parse(duration.Value)
                       from virtualUsers in VirtualUsers.Parse(workers.Value)
                       from failureLimit in ConsecutiveFailureLimit.Parse(maxFailures.Value)
                       select (targetUrl, loadDuration, virtualUsers, failureLimit);
        var scriptDirectory = new DirectoryInfo(resultsFolder.Value);
        return await settings.BindAsync(s => apiLoadTester.RunAsync(
            s.targetUrl,
            s.loadDuration,
            s.virtualUsers,
            s.failureLimit,
            scriptDirectory,
            progress => ReportApiProgress(progress, reportProgress),
            ct));
    }

    private static void ReportApiProgress(ApiLoadTesterProgress progress, ReportPhaseProgressDelegate reportProgress) =>
        progress.Match(
            testStarted => { },
            requestsCounted => reportProgress(PhaseInfo.Starting(
                TestPhase.ApiTest,
                $"API: {requestsCounted.Elapsed.TotalSeconds:F1}s/{requestsCounted.Duration.Value.TotalSeconds:F1}s ({requestsCounted.Requests} req)")),
            testFinished => { });

    // -- Execution (what I do with it) --------------------------------------------

    public static async Task<Result<Output, string>> ExecuteAsync(
        TestConfiguration config,
        Dependencies deps,
        ILogger logger)
    {
        using var _ = LogContext.PushProperty("Phase", "ApiTest");

        try
        {
            logger.LogInformation(
                "Starting API load test for {Duration}s with {Workers} worker(s)",
                config.ApiDuration.Value.TotalSeconds,
                config.ApiWorkers);

            var startTime = DateTime.UtcNow;

            var run = await deps.StartApiLoadTest(
                config.ApiUrl,
                config.ApiDuration,
                config.ApiWorkers,
                config.MaxConsecutiveApiFailures,
                config.ResultsFolder);
            var endTime = DateTime.UtcNow;
            return run.Match(
                success => Completed(success.Value, startTime, endTime, logger),
                failure => Failed(failure.Error, logger));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "API test phase failed: {Message}", ex.Message);
            return new Failure(ex.Message);
        }
    }

    private static Result<Output, string> Completed(ApiLoadTestResult result, DateTime startTime, DateTime endTime, ILogger logger)
    {
        logger.LogInformation(
            "API load test complete: {Requests} requests in {Duration:F2}s ({Rate:F2} req/s, {Failures} failures)",
            result.TotalRequests,
            result.TotalDuration.TotalSeconds,
            result.RequestsPerSecond,
            result.FailedRequests);

        logger.LogInformation(
            "API response times: P95={P95:F2}ms, P99={P99:F2}ms",
            result.P95RequestDurationMs,
            result.P99RequestDurationMs);

        var output = new Output(result, startTime, endTime);
        return new Success(output);
    }

    private static Result<Output, string> Failed(string reason, ILogger logger)
    {
        logger.LogError("API load test failed: {Reason}", reason);
        return new Failure($"API load test failed: {reason}");
    }
}
