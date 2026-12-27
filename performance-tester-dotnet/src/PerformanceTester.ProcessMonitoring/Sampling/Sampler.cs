using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// The decisions of the sampling loop: given the current state and what the shell observed,
/// what happens next and which effects to carry out.
/// </summary>
/// <remarks>
/// <list type="table">
/// <listheader><term>State + observation</term><description>Step</description></listheader>
/// <item><term>Starting + Running</term><description>Keep sampling from this baseline; no actions.</description></item>
/// <item><term>Starting + Exited</term><description>Stop; log and report ProcessExited.</description></item>
/// <item><term>Starting + Unreadable</term><description>Stop; fail the start with the reason. Without a baseline nothing can be measured.</description></item>
/// <item><term>Sampling + Running</term><description>Keep sampling; record the sample and report it (the first one also releases the caller).</description></item>
/// <item><term>Sampling + Exited</term><description>Stop; log and report ProcessExited.</description></item>
/// <item><term>Sampling + Unreadable</term><description>Keep the same state; log that the sample is skipped. The next sample covers the longer interval.</description></item>
/// <item><term>any + Cancelled</term><description>Stop; no actions.</description></item>
/// </list>
/// <para>
/// Unlike SystemMonitoring, which stops after <c>FailedReads.Limit</c> failed reads in a row, sampling keeps going
/// however many reads fail, on purpose: the process is still there (an exited one stops it), a missed read only widens
/// the next sample's interval, and Reporting's <c>MonitorGaps</c> marks the run unranked when the gap passes 5 s. A
/// limit would stop measuring a service that is merely slow to read.
/// </para>
/// </remarks>
internal static class Sampler
{
    /// <summary>
    /// Decides the next step from <paramref name="state"/> and <paramref name="observation"/>.
    /// </summary>
    public static SamplerStep Decide(SamplerState state, Observation observation, SamplingTarget target) =>
        state.Match(
            starting => DecideStarting(observation, target),
            sampling => DecideSampling(sampling, observation, target));

    /// <summary>
    /// Builds the sample for <paramref name="reading"/>, with CPU usage measured since
    /// <paramref name="previousCpu"/>. CPU is rounded to two decimals; memory already is
    /// (<see cref="MemoryMB.ParseBytes"/>).
    /// </summary>
    public static ProcessMetrics ToProcessMetrics(
        Observation.Running reading,
        CpuSample previousCpu,
        SamplingTarget target)
    {
        var cpuPercent = CpuUsage.CalculatePercent(previousCpu, reading.Cpu, target.CpuCount);
        var cpuRounded = Math.Round(cpuPercent.Value, 2);
        // Rounding a non-negative value keeps it non-negative.
        var roundedCpu = CpuPercent.Parse(cpuRounded).OrThrow();
        return new ProcessMetrics(
            Timestamp: reading.Cpu.Timestamp,
            ProcessId: target.ProcessId,
            ProcessName: target.ServiceName,
            CpuPercent: roundedCpu,
            MemoryMB: reading.Memory,
            ThreadCount: reading.ThreadCount);
    }

    private static SamplerStep DecideStarting(Observation observation, SamplingTarget target) =>
        observation.Match<SamplerStep>(
            running => KeepSamplingFromBaseline(running),
            exited => StopBecauseExited(target, SampleCount.Zero),
            unreadable => StopBecauseUnreadable(target, unreadable),
            cancelled => new SamplerStep.StopSampling([]));

    private static SamplerStep DecideSampling(
        SamplerState.Sampling state,
        Observation observation,
        SamplingTarget target) =>
        observation.Match<SamplerStep>(
            running => KeepSamplingWithSample(state, running, target),
            exited => StopBecauseExited(target, state.Count),
            unreadable => KeepSamplingDespiteUnreadable(state, target, unreadable),
            cancelled => new SamplerStep.StopSampling([]));

    private static SamplerStep KeepSamplingFromBaseline(Observation.Running baseline)
    {
        var sampling = new SamplerState.Sampling(baseline.Cpu, SampleCount.Zero);
        return new SamplerStep.KeepSampling(sampling, []);
    }

    private static SamplerStep KeepSamplingWithSample(
        SamplerState.Sampling state,
        Observation.Running reading,
        SamplingTarget target)
    {
        var metrics = ToProcessMetrics(reading, state.PreviousCpu, target);
        var count = state.Count.Next();
        var isFirstSample = state.Count.Value == 0;
        var sampleCollected = new ProcessMonitorProgress.SampleCollected(target.ProcessId, count);
        var firstSampleCollected = new ProcessMonitorProgress.FirstSampleCollected(target.ProcessId, count);
        var record = new SamplerAction.RecordSample(metrics);
        var reportSample = new SamplerAction.Report(sampleCollected);
        var reportFirstSample = new SamplerAction.Report(firstSampleCollected);
        IReadOnlyList<SamplerAction> actions = isFirstSample
            ? [record, reportFirstSample, reportSample, new SamplerAction.SignalFirstSample()]
            : [record, reportSample];
        var next = new SamplerState.Sampling(reading.Cpu, count);
        return new SamplerStep.KeepSampling(next, actions);
    }

    private static SamplerStep KeepSamplingDespiteUnreadable(
        SamplerState.Sampling state,
        SamplingTarget target,
        Observation.Unreadable unreadable)
    {
        IReadOnlyList<SamplerAction> actions = [new SamplerAction.LogReadSkipped(target.ProcessId, unreadable.Error)];
        return new SamplerStep.KeepSampling(state, actions);
    }

    private static SamplerStep StopBecauseUnreadable(SamplingTarget target, Observation.Unreadable unreadable)
    {
        var reason = $"process {target.ProcessId} can't be read: {unreadable.Error.Message}";
        IReadOnlyList<SamplerAction> actions = [new SamplerAction.SignalStartFailed(reason)];
        return new SamplerStep.StopSampling(actions);
    }

    private static SamplerStep StopBecauseExited(SamplingTarget target, SampleCount count)
    {
        var processExited = new ProcessMonitorProgress.ProcessExited(target.ProcessId, count);
        IReadOnlyList<SamplerAction> actions =
        [
            new SamplerAction.LogProcessExited(target.ProcessId),
            new SamplerAction.Report(processExited),
        ];
        return new SamplerStep.StopSampling(actions);
    }
}
