using Dunet;

namespace PerformanceTester.Orchestration;

/// <summary>
/// Something about a measured run that its user should know: the run completed, but a figure is less certain, or
/// the comparison won't rank it. The log has the same events; the CLI shows these to the user.
/// </summary>
[Union]
public partial record RunWarning
{
    /// <summary>
    /// <paramref name="Test"/>'s CPU time spans only <paramref name="Steps"/> steps of the
    /// <paramref name="StepMilliseconds"/> ms CPU clock, so the CPU per unit can be off by up to
    /// <paramref name="ErrorPercent"/> %. The report's margin includes it.
    /// </summary>
    public partial record CpuTimeCoarse(string Test, double Steps, double StepMilliseconds, double ErrorPercent);

    /// <summary>
    /// The service stored <paramref name="Rows"/> rows for <paramref name="EventCount"/> events: the comparison won't
    /// rank the run.
    /// </summary>
    public partial record EventsNotAllStored(int Rows, int EventCount);

    /// <summary>
    /// <paramref name="Lines"/> lines of k6's output in <paramref name="Test"/> couldn't be read: their measurements
    /// are missing from the results.
    /// </summary>
    public partial record K6LinesUnreadable(string Test, int Lines);

    /// <summary>
    /// <paramref name="Monitor"/>'s monitor ("service", "system", "container performancetest-rabbitmq") stopped on its
    /// own before the run ended, because <paramref name="Reason"/>: its figures cover only part of the run. The report
    /// records it in <c>monitoring</c>, and the comparison marks the run when it is the service or the system.
    /// </summary>
    public partial record MonitoringIncomplete(string Monitor, string Reason);
}
