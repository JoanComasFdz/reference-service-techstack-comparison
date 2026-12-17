using System.ComponentModel;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.Sampling;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Tests.Sampling;

public sealed class SamplerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProcessId Pid = ProcessId.FromInt(42);
    private static readonly ServiceName GoService = ServiceName.Parse("goReferenceService").OrThrow();
    private static readonly CpuCount EightCores = CpuCount.Parse(8).OrThrow();
    private static readonly SamplingTarget Target = new(Pid, GoService, EightCores);
    private static readonly CpuSample Baseline = new(TimeSpan.Zero, Start);
    private static readonly Win32Exception AccessDenied = new(13, "Permission denied");

    private static Observation.Running RunningAt(int cpuMilliseconds, int elapsedMilliseconds)
    {
        var cpuTime = TimeSpan.FromMilliseconds(cpuMilliseconds);
        var readAt = Start.AddMilliseconds(elapsedMilliseconds);
        var cpu = new CpuSample(cpuTime, readAt);
        var memory = MemoryMB.Parse(150_000_000 / (1024.0 * 1024.0)).OrThrow();
        var threads = ThreadCount.Parse(12).OrThrow();

        return new Observation.Running(cpu, memory, threads);
    }

    private static SampleCount Count(int count) => SampleCount.Parse(count).OrThrow();

    private static SamplerState.Sampling SamplingAfter(int count)
    {
        var samples = Count(count);

        return new SamplerState.Sampling(Baseline, samples);
    }

    // ---- Starting ----

    [Fact]
    public void Decide_WhenStartingAndRunning_ShouldKeepSamplingFromTheBaselineWithoutActions()
    {
        var starting = new SamplerState.Starting();
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 0);

        var step = Sampler.Decide(starting, reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var expected = new SamplerState.Sampling(reading.Cpu, SampleCount.Zero);
        Assert.Equal(expected, keep.State);
        Assert.Empty(keep.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndExited_ShouldStopAndReportExitedWithNoSamples()
    {
        var starting = new SamplerState.Starting();
        var exited = new Observation.Exited();

        var step = Sampler.Decide(starting, exited, Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        var processExited = new ProcessMonitorProgress.ProcessExited(Pid, SampleCount.Zero);
        IReadOnlyList<SamplerAction> expected =
        [
            new SamplerAction.LogProcessExited(Pid),
            new SamplerAction.Report(processExited),
        ];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndUnreadable_ShouldStopBecauseThereIsNoBaseline()
    {
        var starting = new SamplerState.Starting();
        var unreadable = new Observation.Unreadable(AccessDenied);

        var step = Sampler.Decide(starting, unreadable, Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        IReadOnlyList<SamplerAction> expected = [new SamplerAction.LogReadFailed(Pid, AccessDenied)];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndCancelled_ShouldStopWithoutActions()
    {
        var starting = new SamplerState.Starting();
        var cancelled = new Observation.Cancelled();

        var step = Sampler.Decide(starting, cancelled, Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }

    // ---- Sampling ----

    [Fact]
    public void Decide_WhenFirstSample_ShouldRecordReportBothEventsThenReleaseTheCaller()
    {
        var state = SamplingAfter(0);
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var step = Sampler.Decide(state, reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var one = Count(1);
        var expectedState = new SamplerState.Sampling(reading.Cpu, one);
        var metrics = Sampler.ToProcessMetrics(reading, Baseline, Target);
        var firstSampleCollected = new ProcessMonitorProgress.FirstSampleCollected(Pid, one);
        var sampleCollected = new ProcessMonitorProgress.SampleCollected(Pid, one);
        IReadOnlyList<SamplerAction> expectedActions =
        [
            new SamplerAction.RecordSample(metrics),
            new SamplerAction.Report(firstSampleCollected),
            new SamplerAction.Report(sampleCollected),
            new SamplerAction.SignalFirstSample(),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenLaterSample_ShouldRecordAndReportOnlySampleCollected()
    {
        var state = SamplingAfter(2);
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var step = Sampler.Decide(state, reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var three = Count(3);
        var expectedState = new SamplerState.Sampling(reading.Cpu, three);
        var metrics = Sampler.ToProcessMetrics(reading, Baseline, Target);
        var sampleCollected = new ProcessMonitorProgress.SampleCollected(Pid, three);
        IReadOnlyList<SamplerAction> expectedActions =
        [
            new SamplerAction.RecordSample(metrics),
            new SamplerAction.Report(sampleCollected),
        ];
        Assert.Equal(expectedState, keep.State);
        Assert.Equal(expectedActions, keep.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndExited_ShouldStopAndReportExitedWithTheCount()
    {
        var state = SamplingAfter(5);
        var exited = new Observation.Exited();

        var step = Sampler.Decide(state, exited, Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        var five = Count(5);
        var processExited = new ProcessMonitorProgress.ProcessExited(Pid, five);
        IReadOnlyList<SamplerAction> expected =
        [
            new SamplerAction.LogProcessExited(Pid),
            new SamplerAction.Report(processExited),
        ];
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndUnreadable_ShouldKeepTheSameStateAndLog()
    {
        var state = SamplingAfter(5);
        var unreadable = new Observation.Unreadable(AccessDenied);

        var step = Sampler.Decide(state, unreadable, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        IReadOnlyList<SamplerAction> expected = [new SamplerAction.LogReadFailed(Pid, AccessDenied)];
        Assert.Equal(state, keep.State);
        Assert.Equal(expected, keep.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndCancelled_ShouldStopWithoutActions()
    {
        var state = SamplingAfter(5);
        var cancelled = new Observation.Cancelled();

        var step = Sampler.Decide(state, cancelled, Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }

    // ---- ToProcessMetrics ----

    [Fact]
    public void ToProcessMetrics_ShouldRoundCpuAndMemoryAndKeepTheReadingTime()
    {
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var metrics = Sampler.ToProcessMetrics(reading, Baseline, Target);

        var readAt = Start.AddMilliseconds(300);
        var cpu = CpuPercent.Parse(33.33).OrThrow();
        var memory = MemoryMB.Parse(143.05).OrThrow();
        var threads = ThreadCount.Parse(12).OrThrow();
        var expected = new ProcessMetrics(
            Timestamp: readAt,
            ProcessId: Pid,
            ProcessName: GoService,
            CpuPercent: cpu,
            MemoryMB: memory,
            ThreadCount: threads);
        Assert.Equal(expected, metrics);
    }
}
