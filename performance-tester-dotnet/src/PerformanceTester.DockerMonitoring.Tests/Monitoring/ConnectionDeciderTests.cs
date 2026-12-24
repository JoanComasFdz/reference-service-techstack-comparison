using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Tests.Monitoring;

public sealed class ConnectionDeciderTests
{
    private static readonly ContainerName Postgres = ContainerName.Parse("performance-tester-postgres").OrThrow();
    private static readonly ContainerId OldId = ContainerId.Parse("old-container-id").OrThrow();
    private static readonly ContainerId NewId = ContainerId.Parse("new-container-id").OrThrow();
    private static readonly IAsyncEnumerator<DockerMetrics> Stream = AsyncEnumerable.Empty<DockerMetrics>().GetAsyncEnumerator();
    private static readonly IOException StreamError = new("Connection reset by peer");
    private static readonly TimeSpan FourSeconds = TimeSpan.FromSeconds(4);
    private static readonly DateTime ReadAt = new(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc);

    private static SampleCount ParseSamples(int count) => SampleCount.Parse(count).OrThrow();

    private static AttemptCount ParseAttempts(int count) => AttemptCount.Parse(count).OrThrow();

    private static DockerMetrics BuildMetrics()
    {
        var cpu = CpuPercent.Parse(12.5).OrThrow();
        var memory = MemoryMB.Parse(256).OrThrow();
        return new DockerMetrics(ReadAt, OldId, Postgres, cpu, memory);
    }

    private static ConnectionState.Connecting BuildConnectingAfter(int failures, int samples)
    {
        var failed = ParseAttempts(failures);
        var collected = ParseSamples(samples);
        return new ConnectionState.Connecting(OldId, failed, FourSeconds, collected);
    }

    private static ConnectionState.Reconnecting BuildReconnectingAfter(int failures)
    {
        var failed = ParseAttempts(failures);
        var collected = ParseSamples(3);
        return new ConnectionState.Reconnecting(failed, FourSeconds, collected);
    }

    private static ConnectionState.Streaming BuildStreamingAfter(int samples)
    {
        var collected = ParseSamples(samples);
        return new ConnectionState.Streaming(Stream, collected);
    }

    private static MonitorAction ReportCompleted(int samples)
    {
        var collected = ParseSamples(samples);
        var completed = new DockerMonitorProgress.MonitoringCompleted(Postgres, collected);
        return new MonitorAction.Report(completed);
    }

    // ---- Starting ----

    [Fact]
    public void Decide_WhenStartingAndResolved_ShouldConnectWithNoFailuresAndTheInitialBackoff()
    {
        var starting = new ConnectionState.Starting();
        var resolved = new Resolution.Resolved(OldId);
        var step = ConnectionDecider.Decide(starting, resolved, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var expectedState = new ConnectionState.Connecting(OldId, AttemptCount.Zero, ReconnectPolicy.InitialBackoff, SampleCount.Zero);
        var connecting = new DockerMonitorProgress.Connecting(Postgres, AttemptCount.Zero);
        IReadOnlyList<MonitorAction> expectedActions = [new MonitorAction.Report(connecting)];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndNotFound_ShouldStopAndReportFailed()
    {
        var starting = new ConnectionState.Starting();
        var notFound = new Resolution.NotFound("No such container");
        var step = ConnectionDecider.Decide(starting, notFound, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        var failed = new DockerMonitorProgress.Failed(Postgres, "Failed to resolve container: No such container");
        IReadOnlyList<MonitorAction> expected =
        [
            new MonitorAction.LogResolveFailed("No such container"),
            new MonitorAction.Report(failed),
        ];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndCancelled_ShouldStopAndReportCompletedWithNoSamples()
    {
        var starting = new ConnectionState.Starting();
        var cancelled = new Resolution.Cancelled();
        var step = ConnectionDecider.Decide(starting, cancelled, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        IReadOnlyList<MonitorAction> expected = [ReportCompleted(0)];
        Assert.Equal(expected, stop.Actions);
    }

    // ---- Connecting ----

    [Fact]
    public void Decide_WhenConnectedForTheFirstTime_ShouldStreamRecordTheSampleAndSignalTheFirstSample()
    {
        var connecting = BuildConnectingAfter(failures: 0, samples: 0);
        var first = BuildMetrics();
        var received = new StreamRead.Received(first);
        var step = ConnectionDecider.Decide(connecting, Stream, received, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var one = ParseSamples(1);
        var expectedState = new ConnectionState.Streaming(Stream, one);
        var connectedProgress = new DockerMonitorProgress.Connected(Postgres);
        var sampleProgress = new DockerMonitorProgress.SampleCollected(Postgres, one);
        IReadOnlyList<MonitorAction> expectedActions =
        [
            new MonitorAction.Report(connectedProgress),
            new MonitorAction.RecordSample(first),
            new MonitorAction.Report(sampleProgress),
            new MonitorAction.SignalFirstSample(),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenReconnectedAfterEarlierSamples_ShouldNotSignalTheFirstSampleAgain()
    {
        var connecting = BuildConnectingAfter(failures: 2, samples: 5);
        var first = BuildMetrics();
        var received = new StreamRead.Received(first);
        var step = ConnectionDecider.Decide(connecting, Stream, received, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var six = ParseSamples(6);
        var connectedProgress = new DockerMonitorProgress.Connected(Postgres);
        var sampleProgress = new DockerMonitorProgress.SampleCollected(Postgres, six);
        IReadOnlyList<MonitorAction> expected =
        [
            new MonitorAction.Report(connectedProgress),
            new MonitorAction.RecordSample(first),
            new MonitorAction.Report(sampleProgress),
        ];
        Assert.Equal(expected, keep.Actions);
    }

    [Fact]
    public void Decide_WhenConnectingDrops_ShouldCountOneMoreFailureAndWaitTheCurrentBackoff()
    {
        var connecting = BuildConnectingAfter(failures: 2, samples: 3);
        var error = new Option<Exception>.Some(StreamError);
        var dropped = new StreamRead.Dropped(error);
        var step = ConnectionDecider.Decide(connecting, Stream, dropped, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var three = ParseAttempts(3);
        var expectedState = new ConnectionState.Reconnecting(three, connecting.Backoff, connecting.Samples);
        var disconnected = new DockerMonitorProgress.Disconnected(Postgres, three, connecting.Backoff);
        IReadOnlyList<MonitorAction> expectedActions =
        [
            new MonitorAction.LogDisconnected(error, three, connecting.Backoff),
            new MonitorAction.Report(disconnected),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenConnectingDropsPastTheLimit_ShouldGiveUpAndReportFailed()
    {
        var connecting = BuildConnectingAfter(failures: ReconnectPolicy.MaxAttempts.Value, samples: 3);
        var noError = new Option<Exception>.None();
        var dropped = new StreamRead.Dropped(noError);
        var step = ConnectionDecider.Decide(connecting, Stream, dropped, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        var eleven = ParseAttempts(11);
        var failed = new DockerMonitorProgress.Failed(Postgres, "Connection failed permanently after 11 attempts");
        IReadOnlyList<MonitorAction> expected =
        [
            new MonitorAction.LogGaveUp(eleven),
            new MonitorAction.Report(failed),
        ];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenConnectingIsCancelled_ShouldStopAndReportTheSamplesSoFar()
    {
        var connecting = BuildConnectingAfter(failures: 1, samples: 3);
        var cancelled = new StreamRead.Cancelled();
        var step = ConnectionDecider.Decide(connecting, Stream, cancelled, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        IReadOnlyList<MonitorAction> expected = [ReportCompleted(3)];
        Assert.Equal(expected, stop.Actions);
    }

    // ---- Streaming ----

    [Fact]
    public void Decide_WhenStreamingReceives_ShouldKeepStreamingAndRecordTheSample()
    {
        var streaming = BuildStreamingAfter(samples: 4);
        var metrics = BuildMetrics();
        var received = new StreamRead.Received(metrics);
        var step = ConnectionDecider.Decide(streaming, received, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var five = ParseSamples(5);
        var expectedState = new ConnectionState.Streaming(Stream, five);
        var sampleProgress = new DockerMonitorProgress.SampleCollected(Postgres, five);
        IReadOnlyList<MonitorAction> expectedActions =
        [
            new MonitorAction.RecordSample(metrics),
            new MonitorAction.Report(sampleProgress),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenStreamingDrops_ShouldReconnectAfterTheInitialBackoffCountingOneFailure()
    {
        var streaming = BuildStreamingAfter(samples: 4);
        var noError = new Option<Exception>.None();
        var dropped = new StreamRead.Dropped(noError);
        var step = ConnectionDecider.Decide(streaming, dropped, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var one = ParseAttempts(1);
        var expected = new ConnectionState.Reconnecting(one, ReconnectPolicy.InitialBackoff, streaming.Samples);
        Assert.Equal(expected, keep.State);
    }

    [Fact]
    public void Decide_WhenStreamingIsCancelled_ShouldStopAndReportTheSamples()
    {
        var streaming = BuildStreamingAfter(samples: 4);
        var cancelled = new StreamRead.Cancelled();
        var step = ConnectionDecider.Decide(streaming, cancelled, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        IReadOnlyList<MonitorAction> expected = [ReportCompleted(4)];
        Assert.Equal(expected, stop.Actions);
    }

    // ---- Reconnecting ----

    [Fact]
    public void Decide_WhenTheWaitElapsesAndTheContainerIsFoundAgain_ShouldConnectToItWithALongerBackoff()
    {
        var reconnecting = BuildReconnectingAfter(failures: 2);
        var resolved = new Resolution.Resolved(NewId);
        var step = ConnectionDecider.Decide(reconnecting, resolved, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var backoff = FourSeconds * 2;
        var expectedState = new ConnectionState.Connecting(NewId, reconnecting.Failures, backoff, reconnecting.Samples);
        var connecting = new DockerMonitorProgress.Connecting(Postgres, reconnecting.Failures);
        IReadOnlyList<MonitorAction> expectedActions = [new MonitorAction.Report(connecting)];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenTheWaitElapsesAndTheContainerIsNotFound_ShouldCountOneMoreFailureAndWaitALongerBackoff()
    {
        var reconnecting = BuildReconnectingAfter(failures: 2);
        var notFound = new Resolution.NotFound("No such container");
        var step = ConnectionDecider.Decide(reconnecting, notFound, Postgres);
        var keep = Assert.IsType<MonitorStep.KeepMonitoring>(step);
        var three = ParseAttempts(3);
        var backoff = FourSeconds * 2;
        var expectedState = new ConnectionState.Reconnecting(three, backoff, reconnecting.Samples);
        var disconnected = new DockerMonitorProgress.Disconnected(Postgres, three, backoff);
        IReadOnlyList<MonitorAction> expectedActions =
        [
            new MonitorAction.LogNotFoundOnReconnect("No such container", three, backoff),
            new MonitorAction.Report(disconnected),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenTheContainerIsNotFoundPastTheLimit_ShouldGiveUpAndReportFailed()
    {
        var reconnecting = BuildReconnectingAfter(failures: ReconnectPolicy.MaxAttempts.Value);
        var notFound = new Resolution.NotFound("No such container");
        var step = ConnectionDecider.Decide(reconnecting, notFound, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        var eleven = ParseAttempts(11);
        var failed = new DockerMonitorProgress.Failed(Postgres, "Connection failed permanently after 11 attempts");
        IReadOnlyList<MonitorAction> expected =
        [
            new MonitorAction.LogGaveUp(eleven),
            new MonitorAction.Report(failed),
        ];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenReconnectingIsCancelled_ShouldStopAndReportTheSamples()
    {
        var reconnecting = BuildReconnectingAfter(failures: 2);
        var cancelled = new Resolution.Cancelled();
        var step = ConnectionDecider.Decide(reconnecting, cancelled, Postgres);
        var stop = Assert.IsType<MonitorStep.StopMonitoring>(step);
        IReadOnlyList<MonitorAction> expected = [ReportCompleted(3)];
        Assert.Equal(expected, stop.Actions);
    }
}
