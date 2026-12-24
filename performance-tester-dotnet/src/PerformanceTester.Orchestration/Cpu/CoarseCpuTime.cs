namespace PerformanceTester.Orchestration.Cpu;

/// <summary>
/// A phase's CPU time that spans few steps of the operating system's CPU clock: <paramref name="Steps"/> steps, so the
/// two steps it can be off by are <paramref name="ErrorPercent"/> % of it.
/// </summary>
internal sealed record CoarseCpuTime(double Steps, double ErrorPercent);
