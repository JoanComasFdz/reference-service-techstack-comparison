namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// What the chart shows, before anything is drawn: the title, the five panels top to bottom (throughput, then the CPU
/// and memory of the service, RabbitMQ, PostgreSQL and the machine), and the phases.
/// </summary>
internal sealed record Chart(
    string Title,
    IReadOnlyList<Panel> Panels,
    IReadOnlyList<PhaseLine> PhaseLines,
    IReadOnlyList<PhaseLabel> PhaseLabels);
