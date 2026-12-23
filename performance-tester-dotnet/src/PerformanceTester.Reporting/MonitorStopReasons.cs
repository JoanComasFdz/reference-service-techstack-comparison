using PerformanceTester.Functional;

namespace PerformanceTester.Reporting;

/// <summary>
/// Why each monitor stopped on its own during a run (the service's process exited, the machine couldn't be read, a
/// container's stats stream gave up); none for a monitor that recorded until the run stopped it. It goes into the
/// report's <see cref="MonitoringCoverage"/> (<see cref="ReportSummaries"/>).
/// </summary>
public sealed record MonitorStopReasons(Option<string> Service, Option<string> System, Option<string> RabbitMq, Option<string> Postgres);
