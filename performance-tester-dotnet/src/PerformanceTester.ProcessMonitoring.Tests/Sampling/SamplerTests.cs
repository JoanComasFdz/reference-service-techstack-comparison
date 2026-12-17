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
    private static readonly SamplingTarget Target = new(Pid, ServiceName.Parse("goReferenceService").OrThrow(), CpuCount.Parse(8).OrThrow());
    private static readonly CpuSample Baseline = new(TimeSpan.Zero, Start);
    private static readonly Win32Exception AccessDenied = new(13, "Permission denied");

    private static Observation.Running RunningAt(int cpuMilliseconds, int elapsedMilliseconds) =>
        new(new CpuSample(TimeSpan.FromMilliseconds(cpuMilliseconds), Start.AddMilliseconds(elapsedMilliseconds)),
            Memory: MemoryMB.Parse(150_000_000 / (1024.0 * 1024.0)).OrThrow(),
            ThreadCount: ThreadCount.Parse(12).OrThrow());

    private static SampleCount Count(int count) => SampleCount.Parse(count).OrThrow();

    private static SamplerState.Sampling SamplingAfter(int count) => new(Baseline, Count(count));

    // ---- Starting ----

    [Fact]
    public void Decide_WhenStartingAndRunning_ShouldKeepSamplingFromTheBaselineWithoutActions()
    {
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 0);

        var step = Sampler.Decide(new SamplerState.Starting(), reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        Assert.Equal(new SamplerState.Sampling(reading.Cpu, Count(0)), keep.State);
        Assert.Empty(keep.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndExited_ShouldStopAndReportExitedWithNoSamples()
    {
        var step = Sampler.Decide(new SamplerState.Starting(), new Observation.Exited(), Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Equal<SamplerAction>(
            [
                new SamplerAction.LogProcessExited(Pid),
                new SamplerAction.Report(new ProcessMonitorProgress.ProcessExited(Pid, Count(0))),
            ],
            stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndUnreadable_ShouldStopBecauseThereIsNoBaseline()
    {
        var step = Sampler.Decide(new SamplerState.Starting(), new Observation.Unreadable(AccessDenied), Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Equal<SamplerAction>([new SamplerAction.LogReadFailed(Pid, AccessDenied)], stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndCancelled_ShouldStopWithoutActions()
    {
        var step = Sampler.Decide(new SamplerState.Starting(), new Observation.Cancelled(), Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }

    // ---- Sampling ----

    [Fact]
    public void Decide_WhenFirstSample_ShouldRecordReportBothEventsThenReleaseTheCaller()
    {
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var step = Sampler.Decide(SamplingAfter(0), reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var one = Count(1);
        Assert.Equal(new SamplerState.Sampling(reading.Cpu, one), keep.State);
        Assert.Equal<SamplerAction>(
            [
                new SamplerAction.RecordSample(Sampler.ToProcessMetrics(reading, Baseline, Target)),
                new SamplerAction.Report(new ProcessMonitorProgress.FirstSampleCollected(Pid, one)),
                new SamplerAction.Report(new ProcessMonitorProgress.SampleCollected(Pid, one)),
                new SamplerAction.SignalFirstSample(),
            ],
            keep.Actions);
    }

    [Fact]
    public void Decide_WhenLaterSample_ShouldRecordAndReportOnlySampleCollected()
    {
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var step = Sampler.Decide(SamplingAfter(2), reading, Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var three = Count(3);
        Assert.Equal(new SamplerState.Sampling(reading.Cpu, three), keep.State);
        Assert.Equal<SamplerAction>(
            [
                new SamplerAction.RecordSample(Sampler.ToProcessMetrics(reading, Baseline, Target)),
                new SamplerAction.Report(new ProcessMonitorProgress.SampleCollected(Pid, three)),
            ],
            keep.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndExited_ShouldStopAndReportExitedWithTheCount()
    {
        var step = Sampler.Decide(SamplingAfter(5), new Observation.Exited(), Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Equal<SamplerAction>(
            [
                new SamplerAction.LogProcessExited(Pid),
                new SamplerAction.Report(new ProcessMonitorProgress.ProcessExited(Pid, Count(5))),
            ],
            stop.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndUnreadable_ShouldKeepTheSameStateAndLog()
    {
        var state = SamplingAfter(5);

        var step = Sampler.Decide(state, new Observation.Unreadable(AccessDenied), Target);

        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        Assert.Equal(state, keep.State);
        Assert.Equal<SamplerAction>([new SamplerAction.LogReadFailed(Pid, AccessDenied)], keep.Actions);
    }

    [Fact]
    public void Decide_WhenSamplingAndCancelled_ShouldStopWithoutActions()
    {
        var step = Sampler.Decide(SamplingAfter(5), new Observation.Cancelled(), Target);

        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }

    // ---- ToProcessMetrics ----

    [Fact]
    public void ToProcessMetrics_ShouldRoundCpuAndMemoryAndKeepTheReadingTime()
    {
        var reading = RunningAt(cpuMilliseconds: 100, elapsedMilliseconds: 300);

        var metrics = Sampler.ToProcessMetrics(reading, Baseline, Target);

        Assert.Equal(
            new ProcessMetrics(
                Timestamp: Start.AddMilliseconds(300),
                ProcessId: Pid,
                ProcessName: ServiceName.Parse("goReferenceService").OrThrow(),
                CpuPercent: CpuPercent.Parse(33.33).OrThrow(),
                MemoryMB: MemoryMB.Parse(143.05).OrThrow(),
                ThreadCount: ThreadCount.Parse(12).OrThrow()),
            metrics);
    }
}
