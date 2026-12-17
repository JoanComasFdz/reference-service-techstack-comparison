using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// The decisions of the sampling loop: given the current state and what the shell observed, what happens next and
/// which effects to carry out.
/// </summary>
/// <remarks>
/// <list type="table">
/// <listheader><term>State + observation</term><description>Step</description></listheader>
/// <item><term>Starting + Read</term><description>Sample from now on, with this reading as the CPU baseline. No sample yet.</description></item>
/// <item><term>Sampling + Read</term><description>Record a sample; the first one releases the caller.</description></item>
/// <item><term>Starting or Sampling + Unreadable</term><description>Stop: the run can't be measured without system metrics. Fail the caller if it still waits.</description></item>
/// <item><term>Starting + Cancelled</term><description>Stop.</description></item>
/// <item><term>Sampling + Cancelled</term><description>The host is stopping: take the final samples.</description></item>
/// <item><term>Finishing + Read</term><description>Record a sample; stop after the last one.</description></item>
/// <item><term>Finishing + Unreadable or Cancelled</term><description>Stop, skipping the rest.</description></item>
/// </list>
/// </remarks>
internal static class Sampler
{
    /// <summary>Samples taken after the host starts stopping, so the series ends with the other monitors'.</summary>
    public const int FinalSamples = 2;

    /// <summary>Decides what follows <paramref name="observation"/> in <paramref name="state"/>.</summary>
    public static SamplerStep Decide(SamplerState state, Observation observation) =>
        state.Match(
            starting => DecideStarting(observation),
            sampling => DecideSampling(sampling, observation),
            finishing => DecideFinishing(finishing, observation));

    /// <summary>
    /// The sample for <paramref name="read"/>: the CPU percentage since <paramref name="previousCpu"/> (or the load
    /// Windows reported), the memory, and the seconds since <paramref name="startedAt"/>.
    /// </summary>
    public static SystemMetrics ToMetrics(Observation.Read read, Option<CpuCounters> previousCpu, DateTimeOffset startedAt)
    {
        var cpu = read.Cpu.Match(
            counters => previousCpu.Match(
                previous => CpuUsage.Between(previous.Value, counters.Value),
                none => 0.0),
            percent => percent.Value);
        var cpuPercent = Math.Round(cpu, 2);
        var elapsed = read.At - startedAt;
        var elapsedSeconds = Math.Round(elapsed.TotalSeconds, 3);
        return new SystemMetrics(read.At, elapsedSeconds, cpuPercent, read.Memory.UsedMb, read.Memory.TotalMb, read.Memory.Percent);
    }

    private static SamplerStep DecideStarting(Observation observation) =>
        observation.Match(
            read => StartFromBaseline(read),
            unreadable => StopBecauseUnreadable(unreadable.Reason),
            cancelled => StopWithoutActions());

    private static SamplerStep DecideSampling(SamplerState.Sampling sampling, Observation observation) =>
        observation.Match(
            read => KeepSamplingWithSample(sampling, read),
            unreadable => StopBecauseUnreadable(unreadable.Reason),
            cancelled => StartFinishing(sampling));

    private static SamplerStep DecideFinishing(SamplerState.Finishing finishing, Observation observation) =>
        observation.Match(
            read => FinishWithSample(finishing, read),
            unreadable => SkipFinalSamples(),
            cancelled => SkipFinalSamples());

    private static SamplerStep StartFromBaseline(Observation.Read read)
    {
        var previousCpu = CountersOf(read.Cpu);
        var sampling = new SamplerState.Sampling(previousCpu, SampleCount.Zero, read.At);
        return new SamplerStep.KeepSampling(sampling, []);
    }

    private static SamplerStep KeepSamplingWithSample(SamplerState.Sampling sampling, Observation.Read read)
    {
        var count = sampling.Count.Next();
        var metrics = ToMetrics(read, sampling.PreviousCpu, sampling.StartedAt);
        var previousCpu = CountersOf(read.Cpu);
        var next = sampling with { PreviousCpu = previousCpu, Count = count };
        var actions = Recorded(metrics, count);
        return new SamplerStep.KeepSampling(next, actions);
    }

    private static SamplerStep StartFinishing(SamplerState.Sampling sampling)
    {
        var finishing = new SamplerState.Finishing(sampling.PreviousCpu, sampling.Count, sampling.StartedAt, FinalSamples);
        return new SamplerStep.KeepSampling(finishing, []);
    }

    private static SamplerStep FinishWithSample(SamplerState.Finishing finishing, Observation.Read read)
    {
        var count = finishing.Count.Next();
        var metrics = ToMetrics(read, finishing.PreviousCpu, finishing.StartedAt);
        var actions = Recorded(metrics, count);
        var remaining = finishing.Remaining - 1;
        if (remaining == 0)
        {
            return new SamplerStep.StopSampling(actions);
        }

        var previousCpu = CountersOf(read.Cpu);
        var next = finishing with { PreviousCpu = previousCpu, Count = count, Remaining = remaining };
        return new SamplerStep.KeepSampling(next, actions);
    }

    /// <summary>Record the sample and report it; the first sample also releases the caller.</summary>
    private static IReadOnlyList<SamplerAction> Recorded(SystemMetrics metrics, SampleCount count)
    {
        var record = new SamplerAction.RecordSample(metrics);
        var collected = new SystemMonitorProgress.SampleCollected(count);
        var reportCollected = new SamplerAction.Report(collected);
        if (count.Value != 1)
        {
            return [record, reportCollected];
        }

        var first = new SystemMonitorProgress.FirstSampleCollected(count);
        var reportFirst = new SamplerAction.Report(first);
        return [record, reportFirst, reportCollected, new SamplerAction.SignalFirstSample()];
    }

    private static SamplerStep StopBecauseUnreadable(string reason)
    {
        var failed = new SystemMonitorProgress.Failed(reason);
        IReadOnlyList<SamplerAction> actions =
        [
            new SamplerAction.LogReadFailed(reason),
            new SamplerAction.Report(failed),
            new SamplerAction.FailFirstSample(reason),
        ];
        return new SamplerStep.StopSampling(actions);
    }

    private static SamplerStep SkipFinalSamples()
    {
        IReadOnlyList<SamplerAction> actions = [new SamplerAction.LogFinalSampleSkipped()];
        return new SamplerStep.StopSampling(actions);
    }

    private static SamplerStep StopWithoutActions() => new SamplerStep.StopSampling([]);

    private static Option<CpuCounters> CountersOf(CpuReading cpu) =>
        cpu.Match<Option<CpuCounters>>(
            counters => new Option<CpuCounters>.Some(counters.Value),
            percent => new Option<CpuCounters>.None());
}
