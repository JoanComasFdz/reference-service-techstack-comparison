using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.DockerMonitoring;
using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Cpu;
using PerformanceTester.Orchestration.Events;
using PerformanceTester.Orchestration.Progress;
using PerformanceTester.Orchestration.Results;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Orchestration.Warmup;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;
using PerformanceTester.SystemMonitoring;
using Serilog.Context;

namespace PerformanceTester.Orchestration;

/// <summary>
/// Runs a performance test against one service: Setup → Warmup → EventTest → ApiTest → WriteApiTest → Teardown →
/// Reporting.
/// </summary>
/// <remarks>
/// The run only moves forward, so it is a <see cref="Result{TSuccess, TFailure}"/> railway: each phase hands its output
/// to the next, and the first failure ends the run with its phase and reason. The monitors record from the start of
/// EventTest to the end of WriteApiTest, and stop however those phases end. Teardown (disconnect the publisher and the
/// event consumer) always runs once the measured phases end, whatever ended them; Reporting only runs after a measured
/// run. The slices are constructor dependencies; the configuration, the progress callback and the token are
/// parameters of each run. The event consumer connects in Setup and disconnects in Teardown, so the Orchestrator can
/// run again; one run at a time.
/// </remarks>
public sealed partial class Orchestrator
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Starting performance test run {TestRunId} for service on port {Port}")]
    private partial void LogRunStarting(Guid testRunId, Port port);

    [LoggerMessage(Level = LogLevel.Information, Message = "Performance test run {TestRunId} completed successfully in {DurationSeconds:F2}s")]
    private partial void LogRunCompleted(Guid testRunId, double durationSeconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Performance test run {TestRunId} failed in {Phase}: {Reason}")]
    private partial void LogRunFailed(Guid testRunId, TestPhase phase, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopping the monitors' recordings...")]
    private partial void LogStoppingRecordings();

    [LoggerMessage(Level = LogLevel.Information, Message = "Discovering service process...")]
    private partial void LogDiscoveringService();

    [LoggerMessage(Level = LogLevel.Information, Message = "Service discovered: PID {ProcessId}")]
    private partial void LogServiceDiscovered(ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting the event consumer...")]
    private partial void LogConnectingConsumer();

    [LoggerMessage(Level = LogLevel.Information, Message = "Event consumer connected")]
    private partial void LogConsumerConnected();

    [LoggerMessage(Level = LogLevel.Information, Message = "Warming up Docker API...")]
    private partial void LogWarmingUpDocker();

    [LoggerMessage(Level = LogLevel.Information, Message = "Docker API warmup complete")]
    private partial void LogDockerWarmedUp();

    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing database {DatabaseName}...")]
    private partial void LogClearingDatabase(DatabaseName databaseName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clearing RabbitMQ queues...")]
    private partial void LogClearingQueues();

    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting to RabbitMQ event publisher...")]
    private partial void LogConnectingPublisher();

    [LoggerMessage(Level = LogLevel.Information, Message = "Warmup: {Done} of up to {Limit} {Part}")]
    private partial void LogWarmupBatchDone(int done, int limit, string part);

    [LoggerMessage(Level = LogLevel.Information, Message = "Warmup: {Part} done after {Count} in {DurationSeconds:F1}s, rate steady: {Steady}")]
    private partial void LogWarmupPartDone(string part, int count, double durationSeconds, bool steady);

    [LoggerMessage(Level = LogLevel.Information, Message = "Event throughput test complete: {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/s)")]
    private partial void LogEventTestCompleted(EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Information, Message = "Publishing: {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/s)")]
    private partial void LogEventsPublished(EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Information, Message = "The service used {CpuSeconds:F3}s of CPU in the event test")]
    private partial void LogEventTestCpuUsed(double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Event test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    private partial void LogEventTestCpuCoarse(double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The service stored {Rows} rows for {EventCount} events: the comparison won't rank this run")]
    private partial void LogEventsNotAllStored(RowCount rows, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting event throughput test with {EventCount} events")]
    private partial void LogEventTestStarting(EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting process monitoring for PID {ProcessId}...")]
    private partial void LogStartingProcessMonitoring(ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting system-wide monitoring (CPU: {CpuCount} cores, WSL2: {IsWsl2})...")]
    private partial void LogStartingSystemMonitoring(CpuCount cpuCount, bool isWsl2);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting Docker container monitors...")]
    private partial void LogStartingDockerMonitoring();

    [LoggerMessage(Level = LogLevel.Information, Message = "API test complete: {Requests} requests in {DurationSeconds:F2}s ({RequestsPerSecond:F2} req/s, {Failures} failures)")]
    private partial void LogApiTestCompleted(RequestCount requests, double durationSeconds, double requestsPerSecond, RequestCount failures);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test response times: P95={P95Milliseconds:F2}ms, P99={P99Milliseconds:F2}ms")]
    private partial void LogApiTestResponseTimes(double p95Milliseconds, double p99Milliseconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "API test: the service used {CpuSeconds:F3}s of CPU")]
    private partial void LogApiTestCpuUsed(double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "API test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    private partial void LogApiTestCpuCoarse(double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test complete: {Requests} requests in {DurationSeconds:F2}s ({RequestsPerSecond:F2} req/s, {Failures} failures)")]
    private partial void LogWriteApiTestCompleted(RequestCount requests, double durationSeconds, double requestsPerSecond, RequestCount failures);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test response times: P95={P95Milliseconds:F2}ms, P99={P99Milliseconds:F2}ms")]
    private partial void LogWriteApiTestResponseTimes(double p95Milliseconds, double p99Milliseconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test: the service used {CpuSeconds:F3}s of CPU")]
    private partial void LogWriteApiTestCpuUsed(double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Write API test: the service's CPU time is only {Steps:F0} steps of the {StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures")]
    private partial void LogWriteApiTestCpuCoarse(double steps, double stepMilliseconds, double errorPercent);

    [LoggerMessage(Level = LogLevel.Information, Message = "Write API test: the service stored {Rows} rows for {Successful} successful writes")]
    private partial void LogWritesStored(RowCount rows, int successful);

    [LoggerMessage(Level = LogLevel.Information, Message = "Pausing {DurationSeconds:F1}s before the {Part}")]
    private partial void LogSettling(double durationSeconds, string part);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting {Part} for {DurationSeconds}s with {Workers} worker(s)")]
    private partial void LogApiLoadStarting(string part, double durationSeconds, int workers);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting the publisher, then the event consumer...")]
    private partial void LogDisconnecting();

    [LoggerMessage(Level = LogLevel.Information, Message = "Setup stopped: disconnecting the event consumer...")]
    private partial void LogSetupDisconnectingConsumer();

    [LoggerMessage(Level = LogLevel.Information, Message = "Teardown complete")]
    private partial void LogTeardownCompleted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Metrics collected: {ThroughputSamples} throughput samples, {ProcessSamples} process samples, {SystemSamples} system samples, {RabbitMqSamples} RabbitMQ samples, {PostgresSamples} PostgreSQL samples")]
    private partial void LogMetricsCollected(int throughputSamples, int processSamples, int systemSamples, int rabbitMqSamples, int postgresSamples);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generating JSON reports to {Folder}")]
    private partial void LogWritingReport(ResultsOutputFolder folder);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generating chart to {Folder}")]
    private partial void LogWritingChart(ResultsOutputFolder folder);

    private static readonly TimeSpan ServiceDiscoveryTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan QueueRecoveryDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// How long the run pauses before each measured phase (the event test, the read API test, the write API test), so
    /// the work of the phase before (garbage collection, flushing, the database clearing) doesn't land in the next
    /// one's CPU time and throughput. The same for every service; the pause isn't measured.
    /// </summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(2);

    private readonly ServiceDiscovery _serviceDiscovery;
    private readonly DatabaseCleaner _databaseCleaner;
    private readonly RowCounter _rowCounter;
    private readonly QueueCleaner _queueCleaner;
    private readonly EventPublisher _eventPublisher;
    private readonly EventConsumer _eventConsumer;
    private readonly ProcessMonitor _processMonitor;
    private readonly SystemMonitor _systemMonitor;
    private readonly DockerMonitor _dockerMonitor;
    private readonly ApiLoadTester _apiLoadTester;
    private readonly ApiWarmup _apiWarmup;
    private readonly IMachineDetector _machineDetector;
    private readonly ChartGenerator _chartGenerator;
    private readonly ILogger<Orchestrator> _logger;

    /// <summary>Creates the orchestrator; <see cref="ServiceCollectionExtensions.AddOrchestration"/> registers it.</summary>
    public Orchestrator(
        ServiceDiscovery serviceDiscovery,
        DatabaseCleaner databaseCleaner,
        RowCounter rowCounter,
        QueueCleaner queueCleaner,
        EventPublisher eventPublisher,
        EventConsumer eventConsumer,
        ProcessMonitor processMonitor,
        SystemMonitor systemMonitor,
        DockerMonitor dockerMonitor,
        ApiLoadTester apiLoadTester,
        ApiWarmup apiWarmup,
        IMachineDetector machineDetector,
        ChartGenerator chartGenerator,
        ILogger<Orchestrator> logger)
    {
        _serviceDiscovery = serviceDiscovery;
        _databaseCleaner = databaseCleaner;
        _rowCounter = rowCounter;
        _queueCleaner = queueCleaner;
        _eventPublisher = eventPublisher;
        _eventConsumer = eventConsumer;
        _processMonitor = processMonitor;
        _systemMonitor = systemMonitor;
        _dockerMonitor = dockerMonitor;
        _apiLoadTester = apiLoadTester;
        _apiWarmup = apiWarmup;
        _machineDetector = machineDetector;
        _chartGenerator = chartGenerator;
        _logger = logger;
    }

    /// <summary>
    /// Runs the test described by <paramref name="config"/>, and writes its report to the results folder.
    /// </summary>
    /// <returns>The report; or the phase that failed, and why.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<TestReport, TestRunError>> RunAsync(
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        var testRunId = Guid.NewGuid();
        using var runContext = LogContext.PushProperty("TestRunId", testRunId);
        LogRunStarting(testRunId, config.ServicePort);
        var testStartTime = RunClock.UtcNow.UtcDateTime;
        var setUp = await RunPhaseAsync(
            TestPhase.Setup,
            "Starting service discovery and infrastructure setup",
            () => RunSetupAsync(config, cancellationToken),
            found => ToPhaseCompleted(TestPhase.Setup, $"Setup complete, service PID: {found.ProcessId}"),
            reportProgress);
        var measured = await setUp.BindAsync(service => MeasureThenTearDownAsync(
            testRunId,
            testStartTime,
            config,
            service,
            reportProgress,
            cancellationToken));
        var reported = await measured.BindAsync(run => RunPhaseAsync(
            TestPhase.Reporting,
            "Starting metrics collection and report generation",
            () => ReportAsync(run, config, cancellationToken),
            _ => ToPhaseCompleted(TestPhase.Reporting, "Report generation complete"),
            reportProgress));
        reported.Match(
            report => LogRunCompleted(testRunId, report.Value.TotalRuntimeSeconds),
            failure => LogRunFailed(testRunId, failure.Error.Phase, failure.Error.Message));
        return reported;
    }

    private static readonly TestRunError Stopped = new(TestPhase.Setup, "The run stopped before it was measured");

    /// <summary>
    /// Measures the service Setup connected to, then tears down: Teardown closes both connections whatever ended the
    /// measured phases, a failure or a cancellation included.
    /// </summary>
    private async Task<Result<RunResult, TestRunError>> MeasureThenTearDownAsync(
        Guid testRunId,
        DateTime testStartTime,
        TestConfiguration config,
        ServiceUnderTest service,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        Result<RunResult, TestRunError> measured = new Result<RunResult, TestRunError>.Failure(Stopped);
        try
        {
            measured = await MeasureAsync(testRunId, testStartTime, config, service, reportProgress, cancellationToken);
        }
        finally
        {
            // Not cancellable: the publisher and the consumer must disconnect, whatever ended the run.
            await RunTeardownAsync(measured, service, reportProgress);
        }

        return measured;
    }

    /// <summary>The measured part of the run: Warmup → EventTest → ApiTest → WriteApiTest.</summary>
    private Task<Result<RunResult, TestRunError>> MeasureAsync(
        Guid testRunId,
        DateTime testStartTime,
        TestConfiguration config,
        ServiceUnderTest service,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var warmupStarting = DescribeWarmupStart(config);
        return from warmup in RunPhaseAsync(
                   TestPhase.Warmup,
                   warmupStarting,
                   () => RunWarmupAsync(config, service, cancellationToken),
                   ToWarmupCompleted,
                   reportProgress)
               from recorded in RecordAsync(service, config, reportProgress, cancellationToken)
               select new RunResult(testRunId, testStartTime, service.ProcessId, warmup, recorded.EventTest, recorded.ApiTest, recorded.WriteApiTest, recorded.Samples);
    }

    /// <summary>
    /// The recorded phases: EventTest → ApiTest → WriteApiTest. The event test starts the monitors' recordings; they
    /// stop right after the write API test, or as soon as a phase fails or the run is cancelled.
    /// </summary>
    private async Task<Result<RecordedPhases, TestRunError>> RecordAsync(
        ServiceUnderTest service,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var processId = service.ProcessId;
        var apiTestStarting = string.Create(CultureInfo.InvariantCulture, $"Starting API test for {config.Api.Duration.TotalSeconds}s");
        var writeApiTestStarting = string.Create(CultureInfo.InvariantCulture, $"Starting write API test for {config.Api.Duration.TotalSeconds}s");
        await using var recordings = new MonitorRecordings();
        var measured = from eventTest in RunPhaseAsync(
                           TestPhase.EventTest,
                           $"Starting event test with {config.EventCount} events",
                           () => RunEventTestAsync(service, recordings, config, reportProgress, cancellationToken),
                           ToEventTestCompleted,
                           reportProgress)
                       from apiTest in RunPhaseAsync(
                           TestPhase.ApiTest,
                           apiTestStarting,
                           () => RunApiTestAsync(processId, config, reportProgress, cancellationToken),
                           output => ToApiTestEnded(TestPhase.ApiTest, output),
                           reportProgress)
                       from writeApiTest in RunPhaseAsync(
                           TestPhase.WriteApiTest,
                           writeApiTestStarting,
                           () => RunWriteApiTestAsync(processId, config, reportProgress, cancellationToken),
                           output => ToApiTestEnded(TestPhase.WriteApiTest, output.Api),
                           reportProgress)
                       select (eventTest, apiTest, writeApiTest);
        var phases = await measured;
        LogStoppingRecordings();
        var samples = await recordings.StopAsync();
        return phases.Select(phase => new RecordedPhases(phase.eventTest, phase.apiTest, phase.writeApiTest, samples));
    }

    /// <summary>
    /// Runs one phase: reports it started, runs it with its own log context, and reports how it ended. A failure
    /// becomes the run's error, with the phase.
    /// </summary>
    private async Task<Result<T, TestRunError>> RunPhaseAsync<T>(
        TestPhase phase,
        string startMessage,
        Func<Task<Result<T, string>>> run,
        Func<T, TestRunProgress> ended,
        Action<TestRunProgress> reportProgress)
    {
        using var phaseContext = LogContext.PushProperty("Phase", phase);
        var started = new TestRunProgress.PhaseStarted(phase, startMessage);
        reportProgress(started);
        var result = await run();
        return result.Match(
            success => SucceedPhase(success.Value, ended, reportProgress),
            failure => FailPhase<T>(phase, failure.Error, reportProgress));
    }

    private static Result<T, TestRunError> SucceedPhase<T>(T output, Func<T, TestRunProgress> ended, Action<TestRunProgress> reportProgress)
    {
        var progress = ended(output);
        reportProgress(progress);
        return new Result<T, TestRunError>.Success(output);
    }

    private static Result<T, TestRunError> FailPhase<T>(TestPhase phase, string reason, Action<TestRunProgress> reportProgress)
    {
        var failed = new TestRunProgress.PhaseFailed(phase, reason);
        reportProgress(failed);
        var error = new TestRunError(phase, reason);
        return new Result<T, TestRunError>.Failure(error);
    }

    private static TestRunProgress ToPhaseCompleted(TestPhase phase, string message) => new TestRunProgress.PhaseCompleted(phase, message);

    private static string DescribeWarmupStart(TestConfiguration config)
    {
        var until = config.WarmupMode is WarmupMode.UntilSteady ? "up to " : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Starting warmup: {until}{config.WarmupEventCount.Value:N0} events and {until}{config.WarmupApiCallCount.Value:N0} calls to each API");
    }

    private static TestRunProgress ToWarmupCompleted(WarmupOutput output)
    {
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"Warmup complete: {FormatAmount(output.Events)} events, {FormatAmount(output.ApiCalls)} API calls, {FormatAmount(output.WriteApiCalls)} write API calls");
        return ToPhaseCompleted(TestPhase.Warmup, message);
    }

    private static string FormatAmount(WarmupAmount amount) =>
        string.Create(CultureInfo.InvariantCulture, $"{amount.Count:N0}{(amount.Steady ? string.Empty : " (not steady)")}");

    private static TestRunProgress ToEventTestCompleted(EventTestOutput output)
    {
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"Event test complete: published at {output.PublishMetrics.EventsPerSecond.Value:F2} events/s, {output.StoredRows.Value:N0} of {output.PublishMetrics.EventCount.Value:N0} events stored");
        return ToPhaseCompleted(TestPhase.EventTest, message);
    }

    /// <summary>An aborted API test is reported as failed, but the run goes on with what it measured.</summary>
    private static TestRunProgress ToApiTestEnded(TestPhase phase, ApiTestOutput output) =>
        output.Result.Outcome.Match<TestRunProgress>(
            completed => ToApiTestCompleted(phase, output),
            aborted => new TestRunProgress.PhaseFailed(phase, aborted.Reason));

    private static TestRunProgress ToApiTestCompleted(TestPhase phase, ApiTestOutput output)
    {
        var name = phase is TestPhase.WriteApiTest ? "Write API test" : "API test";
        var message = string.Create(CultureInfo.InvariantCulture, $"{name} complete: {output.Result.RequestsPerSecond.Value:F2} req/s");
        return ToPhaseCompleted(phase, message);
    }

    // ---- Setup ----

    /// <summary>
    /// Finds the service, connects the event consumer, then prepares the rest. Setup hands over both connections only
    /// when it succeeds; otherwise it has closed the consumer's itself.
    /// </summary>
    private Task<Result<ServiceUnderTest, string>> RunSetupAsync(
        TestConfiguration config,
        CancellationToken cancellationToken) =>
        from processId in FindServiceAsync(config, cancellationToken)
        from consumer in ConnectConsumerAsync(cancellationToken)
        from service in PrepareOrDisconnectAsync(processId, consumer, config, cancellationToken)
        select service;

    /// <summary>
    /// Warms Docker up, clears the database and the queues, and connects the publisher. When any of them fails, or the
    /// run is cancelled, it closes <paramref name="consumer"/>: no Teardown runs for a run that wasn't set up.
    /// </summary>
    private async Task<Result<ServiceUnderTest, string>> PrepareOrDisconnectAsync(
        ProcessId processId,
        ConsumerConnection consumer,
        TestConfiguration config,
        CancellationToken cancellationToken)
    {
        Result<ServiceUnderTest, string> prepared = new Result<ServiceUnderTest, string>.Failure("Setup was cancelled");
        try
        {
            prepared = await (
                from dockerWarmedUp in WarmUpDockerAsync(cancellationToken)
                from databaseCleared in ClearDatabaseAsync(config, "Failed to clear database", cancellationToken)
                from queuesCleared in ClearQueuesAsync("Failed to clear RabbitMQ queues", cancellationToken)
                from publisher in ConnectPublisherAsync(cancellationToken)
                select new ServiceUnderTest(processId, consumer, publisher));
            return prepared;
        }
        finally
        {
            // Not cancellable: the consumer must disconnect, whatever stopped Setup.
            await prepared.TapFailureAsync(_ => DisconnectConsumerAsync(consumer));
        }
    }

    private async Task DisconnectConsumerAsync(ConsumerConnection consumer)
    {
        LogSetupDisconnectingConsumer();
        await consumer.DisposeAsync();
    }

    private async Task<Result<ProcessId, string>> FindServiceAsync(TestConfiguration config, CancellationToken cancellationToken)
    {
        LogDiscoveringService();
        var found = await _serviceDiscovery.FindProcessIdAsync(config.ServicePort, ServiceDiscoveryTimeout, cancellationToken);
        found.Tap(LogServiceDiscovered);
        return found;
    }

    /// <summary>Connects the event consumer to RabbitMQ: from here on, it counts the service's events.</summary>
    /// <returns>A failure when RabbitMQ can't be reached.</returns>
    private async Task<Result<ConsumerConnection, string>> ConnectConsumerAsync(CancellationToken cancellationToken)
    {
        LogConnectingConsumer();
        var connected = await _eventConsumer.ConnectAsync(cancellationToken);
        connected.Tap(_ => LogConsumerConnected());
        return connected;
    }

    private async Task<Result<Unit, string>> WarmUpDockerAsync(CancellationToken cancellationToken)
    {
        LogWarmingUpDocker();
        await _dockerMonitor.WarmUpAsync(cancellationToken);
        LogDockerWarmedUp();
        return new Result<Unit, string>.Success(Unit.Value);
    }

    private Task<Result<Unit, string>> ClearDatabaseAsync(TestConfiguration config, string failurePrefix, CancellationToken cancellationToken)
    {
        LogClearingDatabase(config.DatabaseName);
        return _databaseCleaner.ClearAsync(config.DatabaseName, cancellationToken)
            .MapError(error => $"{failurePrefix} '{config.DatabaseName}': {error.Describe()}");
    }

    /// <summary>Purges the queues, then gives the consumers a moment to recover.</summary>
    private async Task<Result<Unit, string>> ClearQueuesAsync(string failurePrefix, CancellationToken cancellationToken)
    {
        LogClearingQueues();
        var cleared = await _queueCleaner.ClearAllAsync(cancellationToken).MapError(error => $"{failurePrefix}: {error}");
        await Task.Delay(QueueRecoveryDelay, cancellationToken);
        return cleared;
    }

    private Task<Result<PublisherConnection, string>> ConnectPublisherAsync(CancellationToken cancellationToken)
    {
        LogConnectingPublisher();
        return _eventPublisher.ConnectAsync(cancellationToken);
    }

    // ---- Warmup ----

    /// <summary>
    /// Warms the service up, unmeasured: events first, then the read API, then the write API, each in batches until
    /// its rate is steady or it reaches its limit (<see cref="SteadyRate"/>; with <see cref="WarmupMode.Fixed"/>, always
    /// to the limit). Then clears the database and the queues again, so the measured test starts empty.
    /// </summary>
    private async Task<Result<WarmupOutput, string>> RunWarmupAsync(
        TestConfiguration config,
        ServiceUnderTest service,
        CancellationToken cancellationToken)
    {
        var start = RunClock.UtcNow.UtcDateTime;
        var eventsPlan = new WarmupPlan(config.WarmupEventCount.Value, SteadyRate.EventBatch, config.WarmupMode);
        var apiPlan = new WarmupPlan(config.WarmupApiCallCount.Value, SteadyRate.ApiCallBatch, config.WarmupMode);
        var read = new LoadRequest.Read(config.ApiUrl);
        var write = new LoadRequest.Write(config.WriteApiUrl);
        var warmedUp = from events in RunInBatchesAsync("events", eventsPlan, size => WarmUpEventsAsync(config, service, size, cancellationToken))
                       from apiCalls in RunInBatchesAsync("API calls", apiPlan, size => CallApiAsync(read, size, cancellationToken))
                       from writeApiCalls in RunInBatchesAsync("write API calls", apiPlan, size => CallApiAsync(write, size, cancellationToken))
                       from databaseCleared in ClearDatabaseAsync(config, "Failed to clear database during warmup", cancellationToken)
                       from queuesCleared in ClearQueuesAsync("Failed to clear RabbitMQ queues during warmup", cancellationToken)
                       select (Events: events, ApiCalls: apiCalls, WriteApiCalls: writeApiCalls);
        var amounts = await warmedUp;
        var end = RunClock.UtcNow.UtcDateTime;
        return from amount in amounts
               select new WarmupOutput(start, end, amount.Events, amount.ApiCalls, amount.WriteApiCalls);
    }

    /// <summary>
    /// Runs one part of the warmup in batches, timing each, for as long as <see cref="WarmupBatcher"/> decides. Each
    /// turn: run the batch the step asks for, then let <see cref="WarmupBatcher"/> decide the next step from its time.
    /// </summary>
    /// <returns>How much ran and whether its rate was steady; or the failure of the batch that failed.</returns>
    private async Task<Result<WarmupAmount, string>> RunInBatchesAsync(
        string what,
        WarmupPlan plan,
        Func<int, Task<Result<Unit, string>>> batch)
    {
        var step = WarmupBatcher.Start(plan);
        while (step is BatchStep.RunBatch run)
        {
            var started = RunClock.UtcNow;
            var ran = await batch(run.Size);
            var finished = RunClock.UtcNow;
            var took = ran.Select(_ => finished - started);
            step = WarmupBatcher.Decide(plan, run.State, run.Size, took);
            LogWarmupBatchDone(run.State.Done + run.Size, plan.Limit, what);
        }

        var outcome = step.Match(run => throw new UnreachableException("The loop only ends on a Stopped step"), stopped => stopped.Outcome);
        outcome.Tap(amount => LogWarmupPartDone(what, amount.Count, amount.Duration.TotalSeconds, amount.Steady));
        return outcome;
    }

    /// <summary>Publishes <paramref name="size"/> events and waits until the service has consumed them.</summary>
    private async Task<Result<Unit, string>> WarmUpEventsAsync(
        TestConfiguration config,
        ServiceUnderTest service,
        int size,
        CancellationToken cancellationToken)
    {
        // A batch is never negative: RunInBatchesAsync only runs one while events remain.
        var count = EventCount.Parse(size).OrThrow();
        var warmedUp = await PublishWhileTracking.RunAsync(
            trackingToken => service.Consumer.TrackEventsAsync(count, config.WarmupInactivityTimeout.Value, _ => { }, trackingToken),
            () => service.Publisher.PublishEventsAsync(count, cancellationToken).MapError(error => $"Warmup: {error}"),
            (_, _) => Unit.Value,
            cancellationToken);
        return warmedUp.Select(_ => Unit.Value);
    }

    /// <summary>Makes <paramref name="request"/> <paramref name="size"/> times: reads the API or posts events to the
    /// write API. A failed call doesn't fail the warmup; a service that stops answering does
    /// (<see cref="ApiWarmup.MaxUnansweredInARow"/>).</summary>
    private async Task<Result<Unit, string>> CallApiAsync(LoadRequest request, int size, CancellationToken cancellationToken)
    {
        var called = await _apiWarmup.CallAsync(request, size, cancellationToken);
        return called.Select(_ => Unit.Value).MapError(error => $"Warmup: {error}");
    }

    // ---- Event test ----

    /// <summary>
    /// The event test: pauses (<see cref="SettleTime"/>), so the warmup's last work is done; starts the monitors'
    /// recordings into <paramref name="recordings"/>; publishes the events while the service consumes them, inside the
    /// measured window (<see cref="MeasureInWindowAsync{T}"/>); then counts the rows the service stored.
    /// </summary>
    private async Task<Result<EventTestOutput, string>> RunEventTestAsync(
        ServiceUnderTest service,
        MonitorRecordings recordings,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var processId = service.ProcessId;
        var tested = from settled in SettleAsync("event test", cancellationToken)
                     from recording in StartRecordingsAsync(processId, recordings, config, cancellationToken)
                     from events in MeasureInWindowAsync(processId, () => PublishAndTrackAsync(service, config, reportProgress, cancellationToken))
                     from rows in CountStoredEventsAsync(config, cancellationToken)
                     let consumed = events.Output
                     select new EventTestOutput(consumed.Published, events.Start, events.End, events.CpuTime, rows, consumed.ThroughputSamples);
        var measured = await tested;
        measured.Tap(output =>
        {
            var duration = output.End - output.Start;
            var eventsPerSecond = config.EventCount.Value / duration.TotalSeconds;
            LogEventTestCompleted(config.EventCount, duration.TotalSeconds, eventsPerSecond);
            LogEventsPublished(output.PublishMetrics.EventCount, output.PublishMetrics.Duration.TotalSeconds, output.PublishMetrics.EventsPerSecond.Value);
            LogEventTestCpuUsed(output.CpuTime.TotalSeconds);
            var coarse = CpuClockSteps.FindCoarse(output.CpuTime, ProcessMonitor.CpuTimeResolution);
            coarse.Tap(found => LogEventTestCpuCoarse(found.Steps, ProcessMonitor.CpuTimeResolution.TotalMilliseconds, found.ErrorPercent));
            var complete = StoredEvents.IsComplete(output.StoredRows, config.EventCount);
            if (!complete)
            {
                LogEventsNotAllStored(output.StoredRows, config.EventCount);
            }
        });
        return measured;
    }

    /// <summary>
    /// Starts the process, system and Docker monitors' recordings, in that order, into <paramref name="recordings"/>.
    /// </summary>
    /// <returns>A failure when a monitor stopped before its first sample.</returns>
    private Task<Result<Unit, string>> StartRecordingsAsync(
        ProcessId processId,
        MonitorRecordings recordings,
        TestConfiguration config,
        CancellationToken cancellationToken)
    {
        LogEventTestStarting(config.EventCount);
        return from process in StartProcessRecordingAsync(processId, recordings, cancellationToken)
               from system in StartSystemRecordingAsync(recordings, cancellationToken)
               from docker in StartDockerRecordingAsync(recordings, cancellationToken)
               select Unit.Value;
    }

    private async Task<Result<Unit, string>> StartProcessRecordingAsync(
        ProcessId processId,
        MonitorRecordings recordings,
        CancellationToken cancellationToken)
    {
        LogStartingProcessMonitoring(processId);
        var started = await _processMonitor.StartAsync(processId, recordings.Stops.Report, cancellationToken)
            .MapError(error => $"Process monitoring failed: {error}");
        started.Tap(recordings.Add);
        return started.Select(_ => Unit.Value);
    }

    private async Task<Result<Unit, string>> StartSystemRecordingAsync(MonitorRecordings recordings, CancellationToken cancellationToken)
    {
        LogStartingSystemMonitoring(_systemMonitor.CpuCount, _systemMonitor.IsWsl2);
        var started = await _systemMonitor.StartAsync(recordings.Stops.Report, cancellationToken)
            .MapError(error => $"System monitoring failed: {error}");
        started.Tap(recordings.Add);
        return started.Select(_ => Unit.Value);
    }

    private async Task<Result<Unit, string>> StartDockerRecordingAsync(MonitorRecordings recordings, CancellationToken cancellationToken)
    {
        LogStartingDockerMonitoring();
        var started = await _dockerMonitor.StartAsync(recordings.Stops.Report, cancellationToken)
            .MapError(error => $"Docker monitoring failed: {error}");
        started.Tap(recordings.Add);
        return started.Select(_ => Unit.Value);
    }

    /// <summary>
    /// Publishes the events while the service consumes them: publishing and consuming run at the same time, and a failed
    /// publish stops the wait at once (<see cref="PublishWhileTracking"/>).
    /// </summary>
    private Task<Result<ConsumedEvents, string>> PublishAndTrackAsync(
        ServiceUnderTest service,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        // Events arrive on RabbitMQ's dispatch thread: the gate makes each read-decide-write of the last report atomic.
        var gate = new Lock();
        var lastReport = DateTimeOffset.MinValue;
        void RelayEventProgress(EventConsumerProgress progress)
        {
            lock (gate)
            {
                var now = RunClock.UtcNow;
                var step = RunProgress.FromEvents(lastReport, now, progress);
                lastReport = step.LastReport;
                step.Report.Tap(reportProgress);
            }
        }

        return PublishWhileTracking.RunAsync(
            trackingToken => service.Consumer.TrackEventsAsync(config.EventCount, config.InactivityTimeout.Value, RelayEventProgress, trackingToken),
            () => service.Publisher.PublishEventsAsync(config.EventCount, cancellationToken),
            (published, samples) => new ConsumedEvents(published, samples),
            cancellationToken);
    }

    /// <summary>
    /// Counts the rows the service stored in the event test, which started from an empty database: one per event when
    /// it did the work it answered for. A count that doesn't match is recorded, not a failure: the report shows it.
    /// </summary>
    private Task<Result<RowCount, string>> CountStoredEventsAsync(TestConfiguration config, CancellationToken cancellationToken) =>
        _rowCounter.CountAsync(config.DatabaseName, cancellationToken);

    // ---- API test ----

    /// <summary>
    /// The read API test: pauses (<see cref="SettleTime"/>), then k6 calls <c>GET /kpi</c> inside the measured window
    /// (<see cref="MeasureInWindowAsync{T}"/>).
    /// </summary>
    private async Task<Result<ApiTestOutput, string>> RunApiTestAsync(
        ProcessId processId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Read(config.ApiUrl);
        var tested = from settled in SettleAsync("API test", cancellationToken)
                     from api in MeasureInWindowAsync(processId, () => LoadApiAsync(request, "API test", config, reportProgress, cancellationToken))
                     select new ApiTestOutput(api.Output, api.Start, api.End, api.CpuTime);
        var measured = await tested;
        measured.Tap(output =>
        {
            LogApiTestCompleted(output.Result.TotalRequests, output.Result.TotalDuration.TotalSeconds, output.Result.RequestsPerSecond.Value, output.Result.FailedRequests);
            LogApiTestResponseTimes(output.Result.P95RequestDurationMs.Value, output.Result.P99RequestDurationMs.Value);
            LogApiTestCpuUsed(output.CpuTime.TotalSeconds);
            var coarse = CpuClockSteps.FindCoarse(output.CpuTime, ProcessMonitor.CpuTimeResolution);
            coarse.Tap(found => LogApiTestCpuCoarse(found.Steps, ProcessMonitor.CpuTimeResolution.TotalMilliseconds, found.ErrorPercent));
        });
        return measured;
    }

    /// <summary>
    /// The write API test: clears the database, so every service's test starts from an empty table, pauses
    /// (<see cref="SettleTime"/>), then k6 posts events to <c>/instrument-status</c> inside the measured window
    /// (<see cref="MeasureInWindowAsync{T}"/>), then the rows the service stored are counted.
    /// </summary>
    private async Task<Result<WriteApiTestOutput, string>> RunWriteApiTestAsync(
        ProcessId processId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Write(config.WriteApiUrl);
        var tested = from cleared in ClearDatabaseAsync(config, "Failed to clear database before the write API test", cancellationToken)
                     from settled in SettleAsync("write API test", cancellationToken)
                     from api in MeasureInWindowAsync(processId, () => LoadApiAsync(request, "Write API test", config, reportProgress, cancellationToken))
                     from rows in _rowCounter.CountAsync(config.DatabaseName, cancellationToken)
                     let output = new ApiTestOutput(api.Output, api.Start, api.End, api.CpuTime)
                     select new WriteApiTestOutput(output, rows);
        var written = await tested;
        written.Tap(output =>
        {
            LogWriteApiTestCompleted(output.Api.Result.TotalRequests, output.Api.Result.TotalDuration.TotalSeconds, output.Api.Result.RequestsPerSecond.Value, output.Api.Result.FailedRequests);
            LogWriteApiTestResponseTimes(output.Api.Result.P95RequestDurationMs.Value, output.Api.Result.P99RequestDurationMs.Value);
            LogWriteApiTestCpuUsed(output.Api.CpuTime.TotalSeconds);
            var coarse = CpuClockSteps.FindCoarse(output.Api.CpuTime, ProcessMonitor.CpuTimeResolution);
            coarse.Tap(found => LogWriteApiTestCpuCoarse(found.Steps, ProcessMonitor.CpuTimeResolution.TotalMilliseconds, found.ErrorPercent));
            var successful = output.Api.Result.TotalRequests.Value - output.Api.Result.FailedRequests.Value;
            LogWritesStored(output.StoredRows, successful);
        });
        return written;
    }

    /// <summary>
    /// Waits <see cref="SettleTime"/> before <paramref name="phase"/>, so the service finishes the work of the phase
    /// before.
    /// </summary>
    private async Task<Result<Unit, string>> SettleAsync(string phase, CancellationToken cancellationToken)
    {
        LogSettling(SettleTime.TotalSeconds, phase);
        await Task.Delay(SettleTime, cancellationToken);
        return new Result<Unit, string>.Success(Unit.Value);
    }

    /// <summary>Runs k6 with <paramref name="request"/>. The script goes to the results folder.</summary>
    private async Task<Result<ApiLoadTestResult, string>> LoadApiAsync(
        LoadRequest request,
        string name,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        LogApiLoadStarting(name, config.Api.Duration.TotalSeconds, config.Api.Workers);
        var scriptDirectory = new DirectoryInfo(config.ResultsFolder.Value);
        var run = await _apiLoadTester.RunAsync(
            request,
            config.Api.LoadDuration,
            config.Api.VirtualUsers,
            config.Api.FailureLimit,
            scriptDirectory,
            progress => ReportApiProgress(progress, reportProgress),
            cancellationToken);
        return run.MapError(error => $"{name} failed: {error}");
    }

    private static void ReportApiProgress(ApiLoadTesterProgress progress, Action<TestRunProgress> reportProgress)
    {
        var reported = RunProgress.FromApi(progress);
        reported.Tap(reportProgress);
    }

    // ---- Measured window ----

    /// <summary>
    /// The measured window, the same for every measured phase: reads the service's CPU time
    /// (<see cref="ProcessMonitor.ReadCpuTime"/>), starts the clock, does <paramref name="work"/>, stops the clock, and
    /// reads the CPU time again. The difference is the CPU the phase used, exactly.
    /// </summary>
    /// <returns>What the work produced, with its window and CPU time; or the first failure: the first CPU read, the work,
    /// then the second CPU read.</returns>
    private async Task<Result<Measured<T>, string>> MeasureInWindowAsync<T>(ProcessId processId, Func<Task<Result<T, string>>> work)
    {
        var cpuAtStart = ReadServiceCpuTime(processId);
        var start = RunClock.UtcNow.UtcDateTime;
        var done = await cpuAtStart.BindAsync(_ => work());
        var end = RunClock.UtcNow.UtcDateTime;
        var cpuAtEnd = ReadServiceCpuTime(processId);
        return from startCpu in cpuAtStart
               from output in done
               from endCpu in cpuAtEnd
               select new Measured<T>(output, start, end, endCpu - startCpu);
    }

    /// <summary>The CPU time the service has used so far (<see cref="ProcessMonitor.ReadCpuTime"/>).</summary>
    private Result<TimeSpan, string> ReadServiceCpuTime(ProcessId processId) =>
        _processMonitor.ReadCpuTime(processId).MapError(error => $"Couldn't read the service's CPU time: {error}");

    // ---- Teardown ----

    /// <summary>
    /// Disconnects the publisher, then the event consumer. The monitors' recordings
    /// stopped already, at the end of the write API test. Reported as a phase only after a measured run; after a
    /// failure or a cancellation it is cleanup.
    /// </summary>
    private async Task RunTeardownAsync(
        Result<RunResult, TestRunError> measured,
        ServiceUnderTest service,
        Action<TestRunProgress> reportProgress)
    {
        using var phaseContext = LogContext.PushProperty("Phase", TestPhase.Teardown);
        var started = new TestRunProgress.PhaseStarted(TestPhase.Teardown, "Disconnecting publisher and event consumer");
        measured.Tap(_ => reportProgress(started));
        LogDisconnecting();
        await service.Publisher.DisposeAsync();
        await service.Consumer.DisposeAsync();
        LogTeardownCompleted();
        var completed = ToPhaseCompleted(TestPhase.Teardown, "Teardown complete");
        measured.Tap(_ => reportProgress(completed));
    }

    // ---- Reporting ----

    /// <summary>
    /// Takes the monitors' samples from the run, detects the machine, builds the report, and writes the JSON files and
    /// the chart to the results folder.
    /// </summary>
    private async Task<Result<TestReport, string>> ReportAsync(RunResult run, TestConfiguration config, CancellationToken cancellationToken)
    {
        var throughputSamples = run.EventTest.ThroughputSamples;
        var processMetrics = run.Samples.Process;
        var systemMetrics = run.Samples.System;
        var rabbitMqName = config.Containers.RabbitMqName.ToContainerName();
        var postgresName = config.Containers.PostgresName.ToContainerName();
        var rabbitMqMetrics = run.Samples.SelectContainer(rabbitMqName);
        var postgresMetrics = run.Samples.SelectContainer(postgresName);
        LogMetricsCollected(throughputSamples.Count, processMetrics.Count, systemMetrics.Count, rabbitMqMetrics.Count, postgresMetrics.Count);
        var machine = await _machineDetector.GetMachineAsync();
        var report = TestReportContent.Build(run, config, processMetrics, systemMetrics, rabbitMqMetrics, postgresMetrics, machine);
        return await WriteReportAsync(report, config, cancellationToken);
    }

    private async Task<Result<TestReport, string>> WriteReportAsync(TestReport report, TestConfiguration config, CancellationToken cancellationToken)
    {
        LogWritingReport(config.ResultsFolder);
        var written = await ReportGenerator.GenerateReportAsync(config.ResultsFolder, report, cancellationToken);
        return await written.BindAsync(_ => WriteChartAsync(report, config, cancellationToken));
    }

    private async Task<Result<TestReport, string>> WriteChartAsync(TestReport report, TestConfiguration config, CancellationToken cancellationToken)
    {
        LogWritingChart(config.ResultsFolder);
        var written = await _chartGenerator.GenerateChartAsync(config.ResultsFolder, report, cancellationToken);
        return written.Select(_ => report);
    }
}
