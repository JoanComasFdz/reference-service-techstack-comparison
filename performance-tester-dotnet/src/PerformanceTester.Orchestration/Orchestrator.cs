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
using PerformanceTester.Orchestration.Events;
using PerformanceTester.Orchestration.Progress;
using PerformanceTester.Orchestration.Results;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Orchestration.Warmup;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.Reporting;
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
public sealed class Orchestrator
{
    private static readonly TimeSpan ServiceDiscoveryTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan QueueRecoveryDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The fewest steps of the CPU clock a phase's CPU time should span (<see cref="WarnIfFewCpuSteps"/>): at 100, the two
    /// steps it can be off by are 2 % of it.
    /// </summary>
    private const double MinCpuSteps = 100;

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
    private readonly ReportGenerator _reportGenerator;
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
        ReportGenerator reportGenerator,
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
        _reportGenerator = reportGenerator;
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
        _logger.LogInformation("Starting performance test run {TestRunId} for service on port {Port}", testRunId, config.ServicePort);
        Result<RunResult, TestRunError> measured = new Result<RunResult, TestRunError>.Failure(Stopped);
        try
        {
            measured = await MeasureAsync(testRunId, config, reportProgress, cancellationToken);
        }
        finally
        {
            // Not cancellable: the publisher and the consumer must disconnect, whatever ended the run.
            await TeardownAsync(measured, reportProgress);
        }

        var reported = await measured.BindAsync(run => PhaseAsync(
            TestPhase.Reporting,
            "Starting metrics collection and report generation",
            () => ReportAsync(run, config, cancellationToken),
            _ => Completed(TestPhase.Reporting, "Report generation complete"),
            reportProgress));
        reported.Match(
            report => LogSucceeded(testRunId, report.Value),
            failure => LogFailed(testRunId, failure.Error));
        return reported;
    }

    private static readonly TestRunError Stopped = new(TestPhase.Setup, "The run stopped before it was measured");

    /// <summary>The measured part of the run: Setup → Warmup → EventTest → ApiTest → WriteApiTest.</summary>
    private Task<Result<RunResult, TestRunError>> MeasureAsync(
        Guid testRunId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var testStartTime = RunClock.UtcNow.UtcDateTime;
        var warmupStarting = WarmupStarting(config);
        return from processId in PhaseAsync(
                   TestPhase.Setup,
                   "Starting service discovery and infrastructure setup",
                   () => SetupAsync(config, cancellationToken),
                   pid => Completed(TestPhase.Setup, $"Setup complete, service PID: {pid}"),
                   reportProgress)
               from warmup in PhaseAsync(
                   TestPhase.Warmup,
                   warmupStarting,
                   () => WarmupAsync(config, cancellationToken),
                   WarmupCompleted,
                   reportProgress)
               from recorded in RecordAsync(processId, config, reportProgress, cancellationToken)
               select new RunResult(testRunId, testStartTime, processId, warmup, recorded.EventTest, recorded.ApiTest, recorded.WriteApiTest, recorded.Samples);
    }

    /// <summary>
    /// The recorded phases: EventTest → ApiTest → WriteApiTest. The event test starts the monitors' recordings; they
    /// stop right after the write API test, or as soon as a phase fails or the run is cancelled.
    /// </summary>
    private async Task<Result<RecordedPhases, TestRunError>> RecordAsync(
        ProcessId processId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var apiTestStarting = string.Create(CultureInfo.InvariantCulture, $"Starting API test for {config.Api.Duration.TotalSeconds}s");
        var writeApiTestStarting = string.Create(CultureInfo.InvariantCulture, $"Starting write API test for {config.Api.Duration.TotalSeconds}s");
        await using var recordings = new MonitorRecordings();
        var measured = from eventTest in PhaseAsync(
                           TestPhase.EventTest,
                           $"Starting event test with {config.EventCount} events",
                           () => EventTestAsync(processId, recordings, config, reportProgress, cancellationToken),
                           EventTestCompleted,
                           reportProgress)
                       from apiTest in PhaseAsync(
                           TestPhase.ApiTest,
                           apiTestStarting,
                           () => ApiTestAsync(processId, config, reportProgress, cancellationToken),
                           output => ApiTestEnded(TestPhase.ApiTest, output),
                           reportProgress)
                       from writeApiTest in PhaseAsync(
                           TestPhase.WriteApiTest,
                           writeApiTestStarting,
                           () => WriteApiTestAsync(processId, config, reportProgress, cancellationToken),
                           output => ApiTestEnded(TestPhase.WriteApiTest, output.Api),
                           reportProgress)
                       select (eventTest, apiTest, writeApiTest);
        var phases = await measured;
        _logger.LogInformation("Stopping the monitors' recordings...");
        var samples = await recordings.StopAsync();
        return phases.Select(phase => new RecordedPhases(phase.eventTest, phase.apiTest, phase.writeApiTest, samples));
    }

    /// <summary>
    /// Runs one phase: reports it started, runs it with its own log context, and reports how it ended. A failure
    /// becomes the run's error, with the phase.
    /// </summary>
    private async Task<Result<T, TestRunError>> PhaseAsync<T>(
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
            success => PhaseSucceeded(success.Value, ended, reportProgress),
            failure => PhaseFailed<T>(phase, failure.Error, reportProgress));
    }

    private static Result<T, TestRunError> PhaseSucceeded<T>(T output, Func<T, TestRunProgress> ended, Action<TestRunProgress> reportProgress)
    {
        var progress = ended(output);
        reportProgress(progress);
        return new Result<T, TestRunError>.Success(output);
    }

    private static Result<T, TestRunError> PhaseFailed<T>(TestPhase phase, string reason, Action<TestRunProgress> reportProgress)
    {
        var failed = new TestRunProgress.PhaseFailed(phase, reason);
        reportProgress(failed);
        var error = new TestRunError(phase, reason);
        return new Result<T, TestRunError>.Failure(error);
    }

    private static TestRunProgress Completed(TestPhase phase, string message) => new TestRunProgress.PhaseCompleted(phase, message);

    private static string WarmupStarting(TestConfiguration config)
    {
        var until = config.WarmupMode is WarmupMode.UntilSteady ? "up to " : string.Empty;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Starting warmup: {until}{config.WarmupEventCount.Value:N0} events and {until}{config.WarmupApiCallCount.Value:N0} calls to each API");
    }

    private static TestRunProgress WarmupCompleted(WarmupOutput output)
    {
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"Warmup complete: {Amount(output.Events)} events, {Amount(output.ApiCalls)} API calls, {Amount(output.WriteApiCalls)} write API calls");
        return Completed(TestPhase.Warmup, message);
    }

    private static string Amount(WarmupAmount amount) =>
        string.Create(CultureInfo.InvariantCulture, $"{amount.Count:N0}{(amount.Steady ? string.Empty : " (not steady)")}");

    private static TestRunProgress EventTestCompleted(EventTestOutput output)
    {
        var message = string.Create(
            CultureInfo.InvariantCulture,
            $"Event test complete: published at {output.PublishMetrics.EventsPerSecond.Value:F2} events/s, {output.StoredRows.Value:N0} of {output.PublishMetrics.EventCount.Value:N0} events stored");
        return Completed(TestPhase.EventTest, message);
    }

    /// <summary>An aborted API test is reported as failed, but the run goes on with what it measured.</summary>
    private static TestRunProgress ApiTestEnded(TestPhase phase, ApiTestOutput output) =>
        output.Result.Outcome.Match<TestRunProgress>(
            completed => ApiTestCompleted(phase, output),
            aborted => new TestRunProgress.PhaseFailed(phase, aborted.Reason));

    private static TestRunProgress ApiTestCompleted(TestPhase phase, ApiTestOutput output)
    {
        var name = phase is TestPhase.WriteApiTest ? "Write API test" : "API test";
        var message = string.Create(CultureInfo.InvariantCulture, $"{name} complete: {output.Result.RequestsPerSecond.Value:F2} req/s");
        return Completed(phase, message);
    }

    // ---- Setup ----

    private Task<Result<ProcessId, string>> SetupAsync(TestConfiguration config, CancellationToken cancellationToken) =>
        from processId in FindServiceAsync(config, cancellationToken)
        from consumerStarted in StartConsumerAsync(cancellationToken)
        from databaseCleared in ClearDatabaseAsync(config, "Failed to clear database", cancellationToken)
        from queuesCleared in ClearQueuesAsync("Failed to clear RabbitMQ queues", cancellationToken)
        from connected in ConnectPublisherAsync(cancellationToken)
        select processId;

    private async Task<Result<ProcessId, string>> FindServiceAsync(TestConfiguration config, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Discovering service process...");
        var found = await _serviceDiscovery.FindProcessIdAsync(config.ServicePort, ServiceDiscoveryTimeout, cancellationToken);
        found.Tap(processId => _logger.LogInformation("Service discovered: PID {ProcessId}", processId.Value));
        return found;
    }

    /// <summary>
    /// Connects the event consumer to RabbitMQ; then warms up the Docker API, whose first call is slow.
    /// </summary>
    /// <returns>A failure when RabbitMQ can't be reached.</returns>
    private async Task<Result<Unit, string>> StartConsumerAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Connecting the event consumer...");
        var connected = await _eventConsumer.ConnectAsync(cancellationToken);
        connected.Tap(_ => _logger.LogInformation("Event consumer connected"));
        return await connected.BindAsync(_ => WarmupDockerAsync(cancellationToken));
    }

    private async Task<Result<Unit, string>> WarmupDockerAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Warming up Docker API...");
        await _dockerMonitor.WarmupAsync(cancellationToken);
        _logger.LogInformation("Docker API warmup complete");
        return new Result<Unit, string>.Success(Unit.Value);
    }

    private Task<Result<Unit, string>> ClearDatabaseAsync(TestConfiguration config, string failurePrefix, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Clearing database {Database}...", config.DatabaseName);
        return _databaseCleaner.ClearAsync(config.DatabaseName, cancellationToken)
            .MapError(error => $"{failurePrefix} '{config.DatabaseName}': {error.Describe()}");
    }

    /// <summary>Purges the queues, then gives the consumers a moment to recover.</summary>
    private async Task<Result<Unit, string>> ClearQueuesAsync(string failurePrefix, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Clearing RabbitMQ queues...");
        var cleared = await _queueCleaner.ClearAllAsync(cancellationToken).MapError(error => $"{failurePrefix}: {error}");
        await Task.Delay(QueueRecoveryDelay, cancellationToken);
        return cleared;
    }

    private Task<Result<Unit, string>> ConnectPublisherAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Connecting to RabbitMQ event publisher...");
        return _eventPublisher.ConnectAsync(cancellationToken);
    }

    // ---- Warmup ----

    /// <summary>
    /// Warms the service up, unmeasured: events first, then the read API, then the write API, each in batches until
    /// its rate is steady or it reaches its limit (<see cref="SteadyRate"/>; with <see cref="WarmupMode.Fixed"/>, always
    /// to the limit). Then clears the database and the queues again, so the measured test starts empty.
    /// </summary>
    private async Task<Result<WarmupOutput, string>> WarmupAsync(TestConfiguration config, CancellationToken cancellationToken)
    {
        var start = RunClock.UtcNow.UtcDateTime;
        var eventsPlan = new WarmupPlan(config.WarmupEventCount.Value, SteadyRate.EventBatch, config.WarmupMode);
        var apiPlan = new WarmupPlan(config.WarmupApiCallCount.Value, SteadyRate.ApiCallBatch, config.WarmupMode);
        var warmedUp = from events in InBatchesAsync("events", eventsPlan, size => WarmupEventsAsync(config, size, cancellationToken))
                       from apiCalls in InBatchesAsync("API calls", apiPlan, size => CallApiAsync(config, size, cancellationToken))
                       from writeApiCalls in InBatchesAsync("write API calls", apiPlan, size => CallWriteApiAsync(config, size, cancellationToken))
                       from databaseCleared in ClearDatabaseAsync(config, "Failed to clear database during warmup", cancellationToken)
                       from queuesCleared in ClearQueuesAsync("Failed to clear RabbitMQ queues during warmup", cancellationToken)
                       let end = RunClock.UtcNow.UtcDateTime
                       select new WarmupOutput(start, end, events, apiCalls, writeApiCalls);
        return await warmedUp;
    }

    /// <summary>
    /// Runs one part of the warmup in batches, timing each, for as long as <see cref="WarmupBatcher"/> decides. Each
    /// turn: run the batch the step asks for, then let <see cref="WarmupBatcher"/> decide the next step from its time.
    /// </summary>
    /// <returns>How much ran and whether its rate was steady; or the failure of the batch that failed.</returns>
    private async Task<Result<WarmupAmount, string>> InBatchesAsync(
        string what,
        WarmupPlan plan,
        Func<int, Task<Result<Unit, string>>> batch)
    {
        var step = WarmupBatcher.Start(plan);
        while (step is BatchStep.RunBatch run)
        {
            var stopwatch = Stopwatch.StartNew();
            var ran = await batch(run.Size);
            var took = ran.Select(_ => stopwatch.Elapsed);
            step = WarmupBatcher.Decide(plan, run.State, run.Size, took);
            _logger.LogInformation("Warmup: {Done} of up to {Limit} {What}", run.State.Done + run.Size, plan.Limit, what);
        }

        var outcome = step.Match(run => throw new UnreachableException("The loop only ends on a Stopped step"), stopped => stopped.Outcome);
        outcome.Tap(amount => _logger.LogInformation("Warmup: {What} done after {Count} in {Seconds:F1}s, rate steady: {Steady}", what, amount.Count, amount.Duration.TotalSeconds, amount.Steady));
        return outcome;
    }

    /// <summary>Publishes <paramref name="size"/> events and waits until the service has consumed them.</summary>
    private async Task<Result<Unit, string>> WarmupEventsAsync(TestConfiguration config, int size, CancellationToken cancellationToken)
    {
        // A batch is never negative: InBatchesAsync only runs one while events remain.
        var count = EventCount.Parse(size).OrThrow();
        var warmedUp = await PublishWhileTracking.RunAsync(
            trackingToken => _eventConsumer.TrackEventsAsync(count, config.WarmupInactivityTimeout.Value, _ => { }, trackingToken),
            () => _eventPublisher.PublishEventsAsync(count, cancellationToken).MapError(error => $"Warmup: {error}"),
            (_, _) => Unit.Value,
            cancellationToken);
        return warmedUp.Select(_ => Unit.Value);
    }

    /// <summary>Calls the read API <paramref name="size"/> times. A failed call doesn't fail the warmup; a
    /// service that stops answering does (<see cref="ApiWarmup.MaxUnansweredInARow"/>).</summary>
    private async Task<Result<Unit, string>> CallApiAsync(TestConfiguration config, int size, CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Read(config.ApiUrl);
        var called = await _apiWarmup.CallAsync(request, size, cancellationToken);
        return called.Select(_ => Unit.Value).MapError(error => $"Warmup: {error}");
    }

    /// <summary>Posts <paramref name="size"/> events to the write API. A failed call doesn't fail the warmup; a
    /// service that stops answering does (<see cref="ApiWarmup.MaxUnansweredInARow"/>).</summary>
    private async Task<Result<Unit, string>> CallWriteApiAsync(TestConfiguration config, int size, CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Write(config.WriteApiUrl);
        var called = await _apiWarmup.CallAsync(request, size, cancellationToken);
        return called.Select(_ => Unit.Value).MapError(error => $"Warmup: {error}");
    }

    // ---- Event test ----

    /// <summary>
    /// The event test: pauses (<see cref="SettleTime"/>), so the warmup's last work is done; starts the monitors'
    /// recordings into <paramref name="recordings"/>; publishes the events while the service consumes them, inside the
    /// measured window (<see cref="InMeasuredWindowAsync{T}"/>); then counts the rows the service stored.
    /// </summary>
    private async Task<Result<EventTestOutput, string>> EventTestAsync(
        ProcessId processId,
        MonitorRecordings recordings,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var tested = from settled in SettleAsync("event test", cancellationToken)
                     from recording in StartRecordingsAsync(processId, recordings, config, cancellationToken)
                     from events in InMeasuredWindowAsync(processId, () => PublishAndTrackAsync(config, reportProgress, cancellationToken))
                     from rows in CountStoredEventsAsync(config, cancellationToken)
                     let consumed = events.Output
                     select new EventTestOutput(consumed.Published, events.Start, events.End, events.CpuTime, rows, consumed.ThroughputSamples);
        var measured = await tested;
        measured.Tap(output => LogEventTest(output, config));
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
        _logger.LogInformation("Starting event throughput test with {Count} events", config.EventCount);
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
        _logger.LogInformation("Starting process monitoring for PID {ProcessId}...", processId.Value);
        var started = await _processMonitor.StartAsync(processId, recordings.Stops.Report, cancellationToken)
            .MapError(error => $"Process monitoring failed: {error}");
        started.Tap(recordings.Add);
        return started.Select(_ => Unit.Value);
    }

    private async Task<Result<Unit, string>> StartSystemRecordingAsync(MonitorRecordings recordings, CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "Starting system-wide monitoring (CPU: {CpuCount} cores, WSL2: {IsWsl2})...",
            _systemMonitor.CpuCount,
            _systemMonitor.IsWsl2);
        var started = await _systemMonitor.StartAsync(recordings.Stops.Report, cancellationToken)
            .MapError(error => $"System monitoring failed: {error}");
        started.Tap(recordings.Add);
        return started.Select(_ => Unit.Value);
    }

    private async Task<Result<Unit, string>> StartDockerRecordingAsync(MonitorRecordings recordings, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting Docker container monitors...");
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
            trackingToken => _eventConsumer.TrackEventsAsync(config.EventCount, config.InactivityTimeout.Value, RelayEventProgress, trackingToken),
            () => _eventPublisher.PublishEventsAsync(config.EventCount, cancellationToken),
            (published, samples) => new ConsumedEvents(published, samples),
            cancellationToken);
    }

    /// <summary>
    /// Counts the rows the service stored in the event test, which started from an empty database: one per event when
    /// it did the work it answered for. A count that doesn't match is recorded, not a failure: the report shows it.
    /// </summary>
    private Task<Result<RowCount, string>> CountStoredEventsAsync(TestConfiguration config, CancellationToken cancellationToken) =>
        _rowCounter.CountAsync(config.DatabaseName, cancellationToken);

    private void LogEventTest(EventTestOutput output, TestConfiguration config)
    {
        var duration = output.End - output.Start;
        _logger.LogInformation(
            "Event throughput test complete: {Count} events in {Duration:F2}s ({Rate:F2} events/s)",
            config.EventCount,
            duration.TotalSeconds,
            config.EventCount.Value / duration.TotalSeconds);
        _logger.LogInformation(
            "Publishing: {Count} events in {Duration:F2}s ({Rate:F2} events/s)",
            output.PublishMetrics.EventCount,
            output.PublishMetrics.Duration.TotalSeconds,
            output.PublishMetrics.EventsPerSecond.Value);
        _logger.LogInformation("The service used {CpuSeconds:F3}s of CPU in the event test", output.CpuTime.TotalSeconds);
        WarnIfFewCpuSteps("Event test", output.CpuTime);
        if (output.StoredRows.Value != config.EventCount.Value)
        {
            _logger.LogWarning(
                "The service stored {Rows} rows for {Count} events: the comparison won't rank this run",
                output.StoredRows,
                config.EventCount);
        }
    }

    // ---- API test ----

    /// <summary>
    /// The read API test: pauses (<see cref="SettleTime"/>), then k6 calls <c>GET /kpi</c> inside the measured window
    /// (<see cref="InMeasuredWindowAsync{T}"/>).
    /// </summary>
    private async Task<Result<ApiTestOutput, string>> ApiTestAsync(
        ProcessId processId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Read(config.ApiUrl);
        var tested = from settled in SettleAsync("API test", cancellationToken)
                     from api in InMeasuredWindowAsync(processId, () => LoadApiAsync(request, "API test", config, reportProgress, cancellationToken))
                     select new ApiTestOutput(api.Output, api.Start, api.End, api.CpuTime);
        var measured = await tested;
        measured.Tap(output => LogApiTest("API test", output));
        return measured;
    }

    /// <summary>
    /// The write API test: clears the database, so every service's test starts from an empty table, pauses
    /// (<see cref="SettleTime"/>), then k6 posts events to <c>/instrument-status</c> inside the measured window
    /// (<see cref="InMeasuredWindowAsync{T}"/>), then the rows the service stored are counted.
    /// </summary>
    private async Task<Result<WriteApiTestOutput, string>> WriteApiTestAsync(
        ProcessId processId,
        TestConfiguration config,
        Action<TestRunProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var request = new LoadRequest.Write(config.WriteApiUrl);
        var tested = from cleared in ClearDatabaseAsync(config, "Failed to clear database before the write API test", cancellationToken)
                     from settled in SettleAsync("write API test", cancellationToken)
                     from api in InMeasuredWindowAsync(processId, () => LoadApiAsync(request, "Write API test", config, reportProgress, cancellationToken))
                     from rows in _rowCounter.CountAsync(config.DatabaseName, cancellationToken)
                     let output = new ApiTestOutput(api.Output, api.Start, api.End, api.CpuTime)
                     select new WriteApiTestOutput(output, rows);
        var written = await tested;
        written.Tap(LogWriteApiTest);
        return written;
    }

    private void LogWriteApiTest(WriteApiTestOutput output)
    {
        LogApiTest("Write API test", output.Api);
        var successful = output.Api.Result.TotalRequests.Value - output.Api.Result.FailedRequests.Value;
        _logger.LogInformation(
            "Write API test: the service stored {Rows} rows for {Successful} successful writes",
            output.StoredRows,
            successful);
    }

    /// <summary>
    /// Waits <see cref="SettleTime"/> before <paramref name="phase"/>, so the service finishes the work of the phase
    /// before.
    /// </summary>
    private async Task<Result<Unit, string>> SettleAsync(string phase, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Pausing {Seconds:F1}s before the {Phase}", SettleTime.TotalSeconds, phase);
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
        _logger.LogInformation(
            "Starting {Name} for {Duration}s with {Workers} worker(s)",
            name,
            config.Api.Duration.TotalSeconds,
            config.Api.Workers);
        var scriptDirectory = new DirectoryInfo(config.ResultsFolder.Value);
        var run = await _apiLoadTester.RunAsync(
            request,
            config.Api.LoadDuration,
            config.Api.VirtualUsers,
            config.Api.FailureLimit,
            scriptDirectory,
            progress => RunProgress.FromApi(progress).Tap(reportProgress),
            cancellationToken);
        return run.MapError(error => $"{name} failed: {error}");
    }

    private void LogApiTest(string name, ApiTestOutput output)
    {
        var result = output.Result;
        _logger.LogInformation(
            "{Name} complete: {Requests} requests in {Duration:F2}s ({Rate:F2} req/s, {Failures} failures)",
            name,
            result.TotalRequests,
            result.TotalDuration.TotalSeconds,
            result.RequestsPerSecond.Value,
            result.FailedRequests);
        _logger.LogInformation(
            "{Name} response times: P95={P95:F2}ms, P99={P99:F2}ms",
            name,
            result.P95RequestDurationMs.Value,
            result.P99RequestDurationMs.Value);
        _logger.LogInformation("{Name}: the service used {CpuSeconds:F3}s of CPU", name, output.CpuTime.TotalSeconds);
        WarnIfFewCpuSteps(name, output.CpuTime);
    }

    /// <summary>
    /// Warns when a phase's CPU time spans fewer than <see cref="MinCpuSteps"/> steps of the operating system's CPU
    /// clock (<see cref="ProcessMonitor.CpuTimeResolution"/>): the two steps it can be off by are then more than 2 % of
    /// it. The CPU margins include them, so the run is still ranked fairly, but its CPU figures are coarse.
    /// </summary>
    private void WarnIfFewCpuSteps(string name, TimeSpan cpuTime)
    {
        var steps = cpuTime / ProcessMonitor.CpuTimeResolution;
        if (steps >= MinCpuSteps)
        {
            return;
        }

        var share = 2 / steps * 100;
        _logger.LogWarning(
            "{Name}: the service's CPU time is only {Steps:F0} steps of the {Step} ms CPU clock, so its CPU per unit can be off by up to {Share:F1} %; run more events or a longer API test for finer CPU figures",
            name,
            steps,
            ProcessMonitor.CpuTimeResolution.TotalMilliseconds,
            share);
    }

    // ---- Measured window ----

    /// <summary>
    /// The measured window, the same for every measured phase: reads the service's CPU time
    /// (<see cref="ProcessMonitor.ReadCpuTime"/>), starts the clock, does <paramref name="work"/>, stops the clock, and
    /// reads the CPU time again. The difference is the CPU the phase used, exactly.
    /// </summary>
    /// <returns>What the work produced, with its window and CPU time; or the first failure: the first CPU read, the work,
    /// then the second CPU read.</returns>
    private async Task<Result<Measured<T>, string>> InMeasuredWindowAsync<T>(ProcessId processId, Func<Task<Result<T, string>>> work)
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
    /// Disconnects the publisher and the event consumer. The monitors' recordings
    /// stopped already, at the end of the write API test. Reported as a phase only after a measured run; after a
    /// failure or a cancellation it is cleanup.
    /// </summary>
    private async Task TeardownAsync(Result<RunResult, TestRunError> measured, Action<TestRunProgress> reportProgress)
    {
        using var phaseContext = LogContext.PushProperty("Phase", TestPhase.Teardown);
        var started = new TestRunProgress.PhaseStarted(TestPhase.Teardown, "Disconnecting publisher and event consumer");
        measured.Tap(_ => reportProgress(started));
        _logger.LogInformation("Disconnecting from RabbitMQ event publisher...");
        await _eventPublisher.DisconnectAsync(CancellationToken.None);
        _logger.LogInformation("Disconnecting the event consumer...");
        await _eventConsumer.DisconnectAsync();
        _logger.LogInformation("Teardown complete");
        var completed = Completed(TestPhase.Teardown, "Teardown complete");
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
        var rabbitMqMetrics = run.Samples.OfContainer(rabbitMqName);
        var postgresMetrics = run.Samples.OfContainer(postgresName);
        _logger.LogInformation(
            "Metrics collected: {Throughput} throughput samples, {Process} process samples, {System} system samples, " +
            "{RabbitMQ} RabbitMQ samples, {Postgres} PostgreSQL samples",
            throughputSamples.Count,
            processMetrics.Count,
            systemMetrics.Count,
            rabbitMqMetrics.Count,
            postgresMetrics.Count);
        var machine = await _machineDetector.GetMachineAsync();
        var report = TestReportContent.Build(run, config, processMetrics, systemMetrics, rabbitMqMetrics, postgresMetrics, machine);
        return await WriteReportAsync(report, config, cancellationToken);
    }

    private async Task<Result<TestReport, string>> WriteReportAsync(TestReport report, TestConfiguration config, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Generating JSON reports to {Folder}", config.ResultsFolder);
        var written = await _reportGenerator.GenerateReportAsync(config.ResultsFolder, report, cancellationToken);
        return await written.BindAsync(_ => WriteChartAsync(report, config, cancellationToken));
    }

    private async Task<Result<TestReport, string>> WriteChartAsync(TestReport report, TestConfiguration config, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Generating chart to {Folder}", config.ResultsFolder);
        var written = await _chartGenerator.GenerateChartAsync(config.ResultsFolder, report, cancellationToken);
        return written.Select(_ => report);
    }

    private void LogSucceeded(Guid testRunId, TestReport report) =>
        _logger.LogInformation(
            "Performance test run {TestRunId} completed successfully in {Duration:F2}s",
            testRunId,
            report.TotalRuntimeSeconds);

    private void LogFailed(Guid testRunId, TestRunError error) =>
        _logger.LogError("Performance test run {TestRunId} failed in {Phase}: {Message}", testRunId, error.Phase, error.Message);
}
