using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.Sampling;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring.Tests.Sampling;

public sealed class SamplerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly MemoryUsage Memory = new(16000.0, 8000.0, 50.0);
    private static readonly CpuCounters Baseline = new(1000, 800);
    private static readonly Option<CpuCounters> BaselineCpu = new Option<CpuCounters>.Some(Baseline);

    private static Observation.Read ReadCounters(long total, long idle, int atMs)
    {
        var counters = new CpuCounters(total, idle);
        var cpu = new CpuReading.Counters(counters);
        var at = Start.AddMilliseconds(atMs);
        return new Observation.Read(at, cpu, Memory);
    }

    private static Observation.Read ReadLoad(double load, int atMs)
    {
        var cpu = new CpuReading.Percent(load);
        var at = Start.AddMilliseconds(atMs);
        return new Observation.Read(at, cpu, Memory);
    }

    private static SamplerState.Sampling SamplingAfter(int count)
    {
        var samples = SampleCount.Parse(count).OrThrow();
        return new SamplerState.Sampling(BaselineCpu, samples);
    }

    private static readonly Observation Unreadable = new Observation.Unreadable("Couldn't read /proc/stat: denied");
    private static readonly Observation Cancelled = new Observation.Cancelled();

    // ---- Starting ----

    [Fact]
    public void Decide_WhenStartingAndRead_ShouldSampleFromThisBaselineWithoutASample()
    {
        var starting = new SamplerState.Starting();
        var read = ReadCounters(1000, 800, atMs: 0);
        var expected = new SamplerState.Sampling(BaselineCpu, SampleCount.Zero);

        var step = Sampler.Decide(starting, read);
        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        Assert.Equal(expected, keep.State);
        Assert.Empty(keep.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndUnreadable_ShouldStopAndFailTheCaller()
    {
        var starting = new SamplerState.Starting();
        var failed = new SystemMonitorProgress.Failed("Couldn't read /proc/stat: denied");
        IReadOnlyList<SamplerAction> expected =
        [
            new SamplerAction.LogReadFailed("Couldn't read /proc/stat: denied"),
            new SamplerAction.Report(failed),
            new SamplerAction.FailFirstSample("Couldn't read /proc/stat: denied"),
        ];

        var step = Sampler.Decide(starting, Unreadable);
        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Equal(expected, stop.Actions);
    }

    [Fact]
    public void Decide_WhenStartingAndCancelled_ShouldStopWithoutActions()
    {
        var starting = new SamplerState.Starting();
        var step = Sampler.Decide(starting, Cancelled);
        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }

    // ---- Sampling ----

    [Fact]
    public void Decide_WhenTheFirstSampleIsRead_ShouldRecordItReportItAndReleaseTheCaller()
    {
        // 1000 ticks since the baseline, 500 of them idle: 50 %. 500 ms after the start.
        var sampling = SamplingAfter(0);
        var read = ReadCounters(2000, 1300, atMs: 500);
        var one = SampleCount.Parse(1).OrThrow();
        var cpu = CpuPercent.Parse(50.0).OrThrow();
        var used = MemoryMB.Parse(8000.0).OrThrow();
        var total = MemoryMB.Parse(16000.0).OrThrow();
        var percent = MemoryPercent.Parse(50.0).OrThrow();
        var metrics = new SystemMetrics(read.At, cpu, used, total, percent);
        var first = new SystemMonitorProgress.FirstSampleCollected(one);
        var collected = new SystemMonitorProgress.SampleCollected(one);
        IReadOnlyList<SamplerAction> expected =
        [
            new SamplerAction.RecordSample(metrics),
            new SamplerAction.Report(first),
            new SamplerAction.Report(collected),
            new SamplerAction.SignalFirstSample(),
        ];
        var nextCpu = new CpuCounters(2000, 1300);
        var expectedCpu = new Option<CpuCounters>.Some(nextCpu);

        var step = Sampler.Decide(sampling, read);
        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        Assert.Equal(expected, keep.Actions);
        var next = Assert.IsType<SamplerState.Sampling>(keep.State);
        Assert.Equal(one, next.Count);
        Assert.Equal(expectedCpu, next.PreviousCpu);
    }

    [Fact]
    public void Decide_WhenALaterSampleIsRead_ShouldNotReleaseTheCallerAgain()
    {
        var sampling = SamplingAfter(4);
        var read = ReadCounters(2000, 1300, atMs: 2500);
        var step = Sampler.Decide(sampling, read);
        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        Assert.Equal(2, keep.Actions.Count);
        Assert.DoesNotContain(keep.Actions, action => action is SamplerAction.SignalFirstSample);
    }

    [Fact]
    public void Decide_WithAWindowsLoad_ShouldUseItAsTheCpuPercentage()
    {
        var noCounters = new Option<CpuCounters>.None();
        var sampling = new SamplerState.Sampling(noCounters, SampleCount.Zero);
        var read = ReadLoad(37.456, atMs: 1000);
        var step = Sampler.Decide(sampling, read);
        var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
        var recorded = Assert.IsType<SamplerAction.RecordSample>(keep.Actions[0]);
        Assert.Equal(37.46, recorded.Metrics.CpuPercent.Value);
        var next = Assert.IsType<SamplerState.Sampling>(keep.State);
        Assert.IsType<Option<CpuCounters>.None>(next.PreviousCpu);
    }

    [Fact]
    public void Decide_WhenSamplingAndUnreadable_ShouldStop()
    {
        var sampling = SamplingAfter(5);
        var step = Sampler.Decide(sampling, Unreadable);
        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Contains(stop.Actions, action => action is SamplerAction.Report { Progress: SystemMonitorProgress.Failed });
    }

    [Fact]
    public void Decide_WhenSamplingAndCancelled_ShouldStopWithoutAFinalSample()
    {
        var sampling = SamplingAfter(5);
        var step = Sampler.Decide(sampling, Cancelled);
        var stop = Assert.IsType<SamplerStep.StopSampling>(step);
        Assert.Empty(stop.Actions);
    }
}
