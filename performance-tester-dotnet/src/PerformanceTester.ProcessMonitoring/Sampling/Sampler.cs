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
/// <item><term>Starting + Unreadable</term><description>Stop; log. Without a baseline nothing can be measured.</description></item>
/// <item><term>Sampling + Running</term><description>Keep sampling; record the sample and report it (the first one also releases the caller).</description></item>
/// <item><term>Sampling + Exited</term><description>Stop; log and report ProcessExited.</description></item>
/// <item><term>Sampling + Unreadable</term><description>Keep the same state; log. The next sample covers the longer interval.</description></item>
/// <item><term>any + Cancelled</term><description>Stop; no actions.</description></item>
/// </list>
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
    /// <paramref name="previousCpu"/>. CPU and memory are rounded to two decimals.
    /// </summary>
    public static ProcessMetrics ToProcessMetrics(
        Observation.Running reading,
        CpuSample previousCpu,
        SamplingTarget target)
    {
        var cpuPercent = CpuUsage.CalculatePercent(previousCpu, reading.Cpu, target.CpuCount);

        // Rounding a non-negative value keeps it non-negative.
        var roundedCpu = CpuPercent.Parse(Math.Round(cpuPercent.Value, 2)).OrThrow();
        var roundedMemory = MemoryMB.Parse(Math.Round(reading.Memory.Value, 2)).OrThrow();

        return new ProcessMetrics(
            Timestamp: reading.Cpu.Timestamp,
            ProcessId: target.ProcessId,
            ProcessName: target.ServiceName,
            CpuPercent: roundedCpu,
            MemoryMB: roundedMemory,
            ThreadCount: reading.ThreadCount);
    }

    private static SamplerStep DecideStarting(Observation observation, SamplingTarget target) =>
        observation.Match<SamplerStep>(
            running => new SamplerStep.KeepSampling(
                new SamplerState.Sampling(running.Cpu, SampleCount.Zero),
                []),
            exited => StopBecauseExited(target, SampleCount.Zero),
            unreadable => new SamplerStep.StopSampling(
                [new SamplerAction.LogReadFailed(target.ProcessId, unreadable.Error)]),
            cancelled => new SamplerStep.StopSampling([]));

    private static SamplerStep DecideSampling(
        SamplerState.Sampling state,
        Observation observation,
        SamplingTarget target) =>
        observation.Match<SamplerStep>(
            running => KeepSamplingWithSample(state, running, target),
            exited => StopBecauseExited(target, state.Count),
            unreadable => new SamplerStep.KeepSampling(
                state,
                [new SamplerAction.LogReadFailed(target.ProcessId, unreadable.Error)]),
            cancelled => new SamplerStep.StopSampling([]));

    private static SamplerStep KeepSamplingWithSample(
        SamplerState.Sampling state,
        Observation.Running reading,
        SamplingTarget target)
    {
        var metrics = ToProcessMetrics(reading, state.PreviousCpu, target);
        var count = state.Count.Next();
        var record = new SamplerAction.RecordSample(metrics);
        var reportSample = new SamplerAction.Report(
            new ProcessMonitorProgress.SampleCollected(target.ProcessId, count));
        var isFirstSample = state.Count.Value == 0;

        IReadOnlyList<SamplerAction> actions = isFirstSample
            ?
            [
                record,
                new SamplerAction.Report(new ProcessMonitorProgress.FirstSampleCollected(target.ProcessId, count)),
                reportSample,
                new SamplerAction.SignalFirstSample(),
            ]
            : [record, reportSample];

        return new SamplerStep.KeepSampling(new SamplerState.Sampling(reading.Cpu, count), actions);
    }

    private static SamplerStep StopBecauseExited(SamplingTarget target, SampleCount count) =>
        new SamplerStep.StopSampling(
        [
            new SamplerAction.LogProcessExited(target.ProcessId),
            new SamplerAction.Report(new ProcessMonitorProgress.ProcessExited(target.ProcessId, count)),
        ]);
}
