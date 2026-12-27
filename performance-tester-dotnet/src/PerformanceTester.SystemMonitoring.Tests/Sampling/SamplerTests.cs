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

    private static SamplerState.Sampling BuildSamplingAfter(int count)
    {
        var samples = SampleCount.Parse(count).OrThrow();
        return new SamplerState.Sampling(BaselineCpu, samples, FailedReads.None);
    }

    private static readonly FailedReads OneFailed = FailedReads.None.Next();

    private static readonly FailedReads TwoFailed = OneFailed.Next();

    private static readonly SamplerAction.LogReadSkipped FirstSkipped = new("Couldn't read /proc/stat: denied", OneFailed);

    private static IReadOnlyList<SamplerAction> BuildStoppedBecauseUnreadable()
    {
        var failed = new SystemMonitorProgress.Failed("Couldn't read /proc/stat: denied");
        return
        [
            new SamplerAction.LogReadFailed("Couldn't read /proc/stat: denied"),
            new SamplerAction.Report(failed),
        ];
    }

    private static IReadOnlyList<SamplerAction> BuildStartFailed()
    {
        var failed = new SystemMonitorProgress.Failed("Couldn't read /proc/stat: denied");
        return
        [
            new SamplerAction.Report(failed),
            new SamplerAction.FailFirstSample("Couldn't read /proc/stat: denied"),
        ];
    }

    private static readonly Observation Unreadable = new Observation.Unreadable("Couldn't read /proc/stat: denied");

    private static readonly Observation Cancelled = new Observation.Cancelled();

    public sealed class Decide
    {
        // ---- Starting ----

        [Fact]
        public void StartingAndRead_SamplesFromThisBaselineWithoutASample()
        {
            var starting = new SamplerState.Starting(FailedReads.None);
            var read = ReadCounters(1000, 800, atMs: 0);
            var expected = new SamplerState.Sampling(BaselineCpu, SampleCount.Zero, FailedReads.None);

            var step = Sampler.Decide(starting, read);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            Assert.Equal(expected, keep.State);
            Assert.Empty(keep.Actions);
        }

        [Fact]
        public void StartingAndUnreadable_TriesAgainAndLogsIt()
        {
            var starting = new SamplerState.Starting(FailedReads.None);
            var expectedState = new SamplerState.Starting(OneFailed);
            IReadOnlyList<SamplerAction> expected = [FirstSkipped];

            var step = Sampler.Decide(starting, Unreadable);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            Assert.Equal(expectedState, keep.State);
            Assert.Equal(expected, keep.Actions);
        }

        [Fact]
        public void StartingAndTheThirdReadInARowIsUnreadable_StopsAndFailsTheCallerWithoutLoggingIt()
        {
            var starting = new SamplerState.Starting(TwoFailed);

            var step = Sampler.Decide(starting, Unreadable);
            var stop = Assert.IsType<SamplerStep.StopSampling>(step);
            var expected = BuildStartFailed();
            Assert.Equal(expected, stop.Actions);
        }

        [Fact]
        public void StartingAndReadAfterAFailedRead_SamplesWithNoFailedReads()
        {
            var starting = new SamplerState.Starting(TwoFailed);
            var read = ReadCounters(1000, 800, atMs: 0);
            var expected = new SamplerState.Sampling(BaselineCpu, SampleCount.Zero, FailedReads.None);

            var step = Sampler.Decide(starting, read);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            Assert.Equal(expected, keep.State);
        }

        [Fact]
        public void StartingAndCancelled_StopsWithoutActions()
        {
            var starting = new SamplerState.Starting(FailedReads.None);
            var step = Sampler.Decide(starting, Cancelled);
            var stop = Assert.IsType<SamplerStep.StopSampling>(step);
            Assert.Empty(stop.Actions);
        }

        // ---- Sampling ----

        [Fact]
        public void TheFirstSampleIsRead_RecordsItReportItAndReleasesTheCaller()
        {
            // 1000 ticks since the baseline, 500 of them idle: 50 %. 500 ms after the start.
            var sampling = BuildSamplingAfter(0);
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
        public void ALaterSampleIsRead_DoesNotReleaseTheCallerAgain()
        {
            var sampling = BuildSamplingAfter(4);
            var read = ReadCounters(2000, 1300, atMs: 2500);
            var step = Sampler.Decide(sampling, read);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            Assert.Equal(2, keep.Actions.Count);
            Assert.DoesNotContain(keep.Actions, action => action is SamplerAction.SignalFirstSample);
        }

        [Fact]
        public void AWindowsLoad_UsesItAsTheCpuPercentage()
        {
            var noCounters = new Option<CpuCounters>.None();
            var sampling = new SamplerState.Sampling(noCounters, SampleCount.Zero, FailedReads.None);
            var read = ReadLoad(37.456, atMs: 1000);
            var step = Sampler.Decide(sampling, read);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            var recorded = Assert.IsType<SamplerAction.RecordSample>(keep.Actions[0]);
            Assert.Equal(37.46, recorded.Metrics.CpuPercent.Value);
            var next = Assert.IsType<SamplerState.Sampling>(keep.State);
            Assert.IsType<Option<CpuCounters>.None>(next.PreviousCpu);
        }

        [Fact]
        public void SamplingAndUnreadable_KeepsTheBaselineAndLogsIt()
        {
            var sampling = BuildSamplingAfter(5);
            var expectedState = sampling with { FailedInARow = OneFailed };
            IReadOnlyList<SamplerAction> expected = [FirstSkipped];

            var step = Sampler.Decide(sampling, Unreadable);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            Assert.Equal(expectedState, keep.State);
            Assert.Equal(expected, keep.Actions);
        }

        [Fact]
        public void SamplingBeforeTheFirstSampleAndTheThirdReadInARowIsUnreadable_StopsAndFailsTheCallerWithoutLoggingIt()
        {
            var sampling = BuildSamplingAfter(0) with { FailedInARow = TwoFailed };

            var step = Sampler.Decide(sampling, Unreadable);
            var stop = Assert.IsType<SamplerStep.StopSampling>(step);
            var expected = BuildStartFailed();
            Assert.Equal(expected, stop.Actions);
        }

        [Fact]
        public void SamplingAndTheThirdReadInARowIsUnreadable_StopsAndLogsIt()
        {
            var sampling = BuildSamplingAfter(5) with { FailedInARow = TwoFailed };

            var step = Sampler.Decide(sampling, Unreadable);
            var stop = Assert.IsType<SamplerStep.StopSampling>(step);
            var expected = BuildStoppedBecauseUnreadable();
            Assert.Equal(expected, stop.Actions);
        }

        [Fact]
        public void ReadAfterAFailedRead_MeasuresTheCpuSinceTheLastReadThatWorked()
        {
            // The read at 500 ms failed: 1000 ticks since the baseline at 0 ms, 250 of them idle, give 75 % over 1 s.
            var sampling = BuildSamplingAfter(1) with { FailedInARow = OneFailed };
            var read = ReadCounters(2000, 1050, atMs: 1000);

            var step = Sampler.Decide(sampling, read);
            var keep = Assert.IsType<SamplerStep.KeepSampling>(step);
            var recorded = Assert.IsType<SamplerAction.RecordSample>(keep.Actions[0]);
            Assert.Equal(75.0, recorded.Metrics.CpuPercent.Value);
            var next = Assert.IsType<SamplerState.Sampling>(keep.State);
            Assert.Equal(FailedReads.None, next.FailedInARow);
        }

        [Fact]
        public void SamplingAndCancelled_StopsWithoutAFinalSample()
        {
            var sampling = BuildSamplingAfter(5);
            var step = Sampler.Decide(sampling, Cancelled);
            var stop = Assert.IsType<SamplerStep.StopSampling>(step);
            Assert.Empty(stop.Actions);
        }
    }
}
