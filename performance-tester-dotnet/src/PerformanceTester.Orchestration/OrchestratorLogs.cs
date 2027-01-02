using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>The log events of <see cref="Orchestrator"/>.</summary>
internal static partial class OrchestratorLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Starting performance test run {TestRunId} with tester {TesterVersion}: port {Port}, database {Database}, {EventCount} events, API tests of {ApiDurationSeconds}s with {Workers} workers, warmup {WarmupMode} (up to {WarmupEvents} events, {WarmupApiCalls} calls), inactivity timeout {InactivityTimeoutSeconds}s, results in {ResultsFolder}")]
    public static partial void LogRunStarting(
        this ILogger logger,
        Guid testRunId,
        string testerVersion,
        Port port,
        DatabaseName database,
        EventCount eventCount,
        double apiDurationSeconds,
        int workers,
        WarmupMode warmupMode,
        WarmupEventsCount warmupEvents,
        WarmupApiCallsCount warmupApiCalls,
        double inactivityTimeoutSeconds,
        ResultsOutputFolder resultsFolder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Performance test run {TestRunId} was cancelled")]
    public static partial void LogRunCancelled(this ILogger logger, Guid testRunId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Performance test run {TestRunId} completed successfully in {DurationSeconds:F2}s")]
    public static partial void LogRunCompleted(this ILogger logger, Guid testRunId, double durationSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Performance test run {TestRunId} failed in {Phase}: {Reason}")]
    public static partial void LogRunFailed(this ILogger logger, Guid testRunId, TestPhase phase, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopping the monitors' recordings...")]
    public static partial void LogStoppingRecordings(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Discovering service process...")]
    public static partial void LogDiscoveringService(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Service discovered: PID {ProcessId}")]
    public static partial void LogServiceDiscovered(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting the event consumer...")]
    public static partial void LogConnectingConsumer(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Event consumer connected")]
    public static partial void LogConsumerConnected(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Warming up Docker API...")]
    public static partial void LogWarmingUpDocker(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Docker API warmup complete")]
    public static partial void LogDockerWarmedUp(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing database {DatabaseName}...")]
    public static partial void LogClearingDatabase(this ILogger logger, DatabaseName databaseName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing RabbitMQ queues...")]
    public static partial void LogClearingQueues(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting to RabbitMQ event publisher...")]
    public static partial void LogConnectingPublisher(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Warmup: {Done} of up to {Limit} {Part}")]
    public static partial void LogWarmupBatchDone(this ILogger logger, int done, int limit, string part);

    [LoggerMessage(Level = LogLevel.Information, Message = "Warmup: {Part} done after {Count} in {DurationSeconds:F1}s, rate steady: {Steady}")]
    public static partial void LogWarmupPartDone(this ILogger logger, string part, int count, double durationSeconds, bool steady);

    [LoggerMessage(Level = LogLevel.Information, Message = "Event throughput test complete: {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/s)")]
    public static partial void LogEventTestCompleted(this ILogger logger, EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Information, Message = "Publishing: {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/s)")]
    public static partial void LogEventsPublished(this ILogger logger, EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Information, Message = "The service used {CpuSeconds:F3}s of CPU in the event test")]
    public static partial void LogEventTestCpuUsed(this ILogger logger, double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Event test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    public static partial void LogEventTestCpuCoarse(this ILogger logger, double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Information, Message = "The service stored {Rows} rows for {EventCount} events: the comparison won't rank this run")]
    public static partial void LogEventsNotAllStored(this ILogger logger, RowCount rows, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting event throughput test with {EventCount} events")]
    public static partial void LogEventTestStarting(this ILogger logger, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting process monitoring for PID {ProcessId}...")]
    public static partial void LogStartingProcessMonitoring(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting system-wide monitoring (CPU: {CpuCount} cores, WSL2: {IsWsl2})...")]
    public static partial void LogStartingSystemMonitoring(this ILogger logger, CpuCount cpuCount, bool isWsl2);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting Docker container monitors...")]
    public static partial void LogStartingDockerMonitoring(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test complete: {Requests} requests in {DurationSeconds:F2}s ({RequestsPerSecond:F2} req/s, {Failures} failures)")]
    public static partial void LogApiTestCompleted(this ILogger logger, RequestCount requests, double durationSeconds, double requestsPerSecond, RequestCount failures);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test response times: P95={P95Milliseconds:F2}ms, P99={P99Milliseconds:F2}ms")]
    public static partial void LogApiTestResponseTimes(this ILogger logger, double p95Milliseconds, double p99Milliseconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test: the service used {CpuSeconds:F3}s of CPU")]
    public static partial void LogApiTestCpuUsed(this ILogger logger, double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    public static partial void LogApiTestCpuCoarse(this ILogger logger, double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test complete: {Requests} requests in {DurationSeconds:F2}s ({RequestsPerSecond:F2} req/s, {Failures} failures)")]
    public static partial void LogWriteApiTestCompleted(this ILogger logger, RequestCount requests, double durationSeconds, double requestsPerSecond, RequestCount failures);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test response times: P95={P95Milliseconds:F2}ms, P99={P99Milliseconds:F2}ms")]
    public static partial void LogWriteApiTestResponseTimes(this ILogger logger, double p95Milliseconds, double p99Milliseconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test: the service used {CpuSeconds:F3}s of CPU")]
    public static partial void LogWriteApiTestCpuUsed(this ILogger logger, double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    public static partial void LogWriteApiTestCpuCoarse(this ILogger logger, double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test: the service stored {Rows} rows for {Successful} successful writes")]
    public static partial void LogWritesStored(this ILogger logger, RowCount rows, int successful);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pausing {DurationSeconds:F1}s before the {Part}")]
    public static partial void LogSettling(this ILogger logger, double durationSeconds, string part);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting {Part} for {DurationSeconds}s with {Workers} worker(s)")]
    public static partial void LogApiLoadStarting(this ILogger logger, string part, double durationSeconds, int workers);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopping the service the run started...")]
    public static partial void LogStoppingService(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting the publisher, then the event consumer...")]
    public static partial void LogDisconnecting(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Setup stopped: disconnecting the event consumer...")]
    public static partial void LogSetupDisconnectingConsumer(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Teardown complete")]
    public static partial void LogTeardownCompleted(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Metrics collected: {ThroughputSamples} throughput samples, {ProcessSamples} process samples, {SystemSamples} system samples, {RabbitMqSamples} RabbitMQ samples, {PostgresSamples} PostgreSQL samples")]
    public static partial void LogMetricsCollected(this ILogger logger, int throughputSamples, int processSamples, int systemSamples, int rabbitMqSamples, int postgresSamples);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generating JSON reports to {Folder}")]
    public static partial void LogWritingReport(this ILogger logger, ResultsOutputFolder folder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generating chart to {Folder}")]
    public static partial void LogWritingChart(this ILogger logger, ResultsOutputFolder folder);
}
