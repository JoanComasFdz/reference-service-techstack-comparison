using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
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
/// <item><term>Starting or Sampling + Unreadable</term><description>Keep the state and log: the next read covers the longer interval. On the <see cref="FailedReads.Limit"/>th failed read in a row, stop: the system can't be read. Before the first sample, fail the caller, who reports it; after it, log it.</description></item>
/// <item><term>Starting + Cancelled</term><description>Stop.</description></item>
/// <item><term>Sampling + Cancelled</term><description>The host is stopping: stop.</description></item>
/// </list>
/// </remarks>
internal static class Sampler
{
    /// <summary>Decides what follows <paramref name="observation"/> in <paramref name="state"/>.</summary>
    public static SamplerStep Decide(SamplerState state, Observation observation) =>
        state.Match(
            starting => DecideStarting(starting, observation),
            sampling => DecideSampling(sampling, observation));

    /// <summary>
    /// The sample for <paramref name="read"/>: the CPU percentage since <paramref name="previousCpu"/> (or the load
    /// Windows reported), and the memory.
    /// </summary>
    public static SystemMetrics ToMetrics(Observation.Read read, Option<CpuCounters> previousCpu)
    {
        var cpu = read.Cpu.Match(
            counters => previousCpu.Match(
                previous => CpuUsage.CalculateBetween(previous.Value, counters.Value),
                none => 0.0),
            percent => percent.Value);
        // The operating system reports these: CpuUsage clamps the CPU share to 0-100, Windows reports a load from 0 to
        // 100, and memory in use can't be negative or more than the total. Rounding keeps them non-negative.
        var roundedCpu = Math.Round(cpu, 2);
        var cpuPercent = CpuPercent.Parse(roundedCpu).OrThrow();
        var used = MemoryMB.Parse(read.Memory.UsedMb).OrThrow();
        var total = MemoryMB.Parse(read.Memory.TotalMb).OrThrow();
        var percent = MemoryPercent.Parse(read.Memory.Percent).OrThrow();
        return new SystemMetrics(read.At, cpuPercent, used, total, percent);
    }

    private static SamplerStep DecideStarting(SamplerState.Starting starting, Observation observation) =>
        observation.Match(
            read => StartFromBaseline(read),
            unreadable => DecideStartingUnreadable(starting, unreadable.Reason),
            cancelled => StopWithoutActions());

    private static SamplerStep DecideSampling(SamplerState.Sampling sampling, Observation observation) =>
        observation.Match(
            read => KeepSamplingWithSample(sampling, read),
            unreadable => DecideSamplingUnreadable(sampling, unreadable.Reason),
            cancelled => StopWithoutActions());

    private static SamplerStep StartFromBaseline(Observation.Read read)
    {
        var previousCpu = ToCounters(read.Cpu);
        var sampling = new SamplerState.Sampling(previousCpu, SampleCount.Zero, FailedReads.None);
        return new SamplerStep.KeepSampling(sampling, []);
    }

    private static SamplerStep DecideStartingUnreadable(SamplerState.Starting starting, string reason)
    {
        var failedInARow = starting.FailedInARow.Next();
        var next = new SamplerState.Starting(failedInARow);
        return SkipOrStop(next, failedInARow, reason, FailStart);
    }

    private static SamplerStep DecideSamplingUnreadable(SamplerState.Sampling sampling, string reason)
    {
        var failedInARow = sampling.FailedInARow.Next();
        var next = sampling with { FailedInARow = failedInARow };
        var stop = sampling.Count == SampleCount.Zero ? FailStart : (Func<string, SamplerStep>)StopBecauseUnreadable;
        return SkipOrStop(next, failedInARow, reason, stop);
    }

    /// <summary>
    /// After a failed read: go on in <paramref name="next"/>, whose CPU baseline is the last read that worked,
    /// unless <paramref name="failedInARow"/> has reached <see cref="FailedReads.Limit"/>: then <paramref name="stop"/>.
    /// </summary>
    private static SamplerStep SkipOrStop(
        SamplerState next,
        FailedReads failedInARow,
        string reason,
        Func<string, SamplerStep> stop)
    {
        if (failedInARow >= FailedReads.Limit)
        {
            return stop(reason);
        }

        IReadOnlyList<SamplerAction> actions = [new SamplerAction.LogReadSkipped(reason, failedInARow)];
        return new SamplerStep.KeepSampling(next, actions);
    }

    private static SamplerStep KeepSamplingWithSample(SamplerState.Sampling sampling, Observation.Read read)
    {
        var count = sampling.Count.Next();
        var metrics = ToMetrics(read, sampling.PreviousCpu);
        var previousCpu = ToCounters(read.Cpu);
        var next = new SamplerState.Sampling(previousCpu, count, FailedReads.None);
        var actions = ToRecordActions(metrics, count);
        return new SamplerStep.KeepSampling(next, actions);
    }

    /// <summary>Record the sample and report it; the first sample also releases the caller.</summary>
    private static IReadOnlyList<SamplerAction> ToRecordActions(SystemMetrics metrics, SampleCount count)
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

    /// <summary>
    /// Stops before the first sample: the caller still waits, so its start fails with the reason, and the caller
    /// reports it. Nothing is logged here.
    /// </summary>
    private static SamplerStep FailStart(string reason)
    {
        var failed = new SystemMonitorProgress.Failed(reason);
        IReadOnlyList<SamplerAction> actions =
        [
            new SamplerAction.Report(failed),
            new SamplerAction.FailFirstSample(reason),
        ];
        return new SamplerStep.StopSampling(actions);
    }

    /// <summary>Stops after the first sample: the run goes on without the system's figures, so log it.</summary>
    private static SamplerStep StopBecauseUnreadable(string reason)
    {
        var failed = new SystemMonitorProgress.Failed(reason);
        IReadOnlyList<SamplerAction> actions =
        [
            new SamplerAction.LogReadFailed(reason),
            new SamplerAction.Report(failed),
        ];
        return new SamplerStep.StopSampling(actions);
    }

    private static SamplerStep StopWithoutActions() => new SamplerStep.StopSampling([]);

    private static Option<CpuCounters> ToCounters(CpuReading cpu) =>
        cpu.Match<Option<CpuCounters>>(
            counters => new Option<CpuCounters>.Some(counters.Value),
            percent => new Option<CpuCounters>.None());
}
