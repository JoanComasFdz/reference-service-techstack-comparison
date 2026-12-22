namespace PerformanceTester.Reporting;

/// <summary>
/// How completely each monitor sampled the run's measured window (<see cref="MonitorCoverage"/>), computed when the test
/// ends. A monitor that stops early or skips part of the window leaves averages that look complete but aren't, so the
/// comparison flags a run whose service or system monitor did so, and ranks it nowhere.
/// </summary>
public sealed record MonitoringCoverage
{
    /// <summary>The service's process.</summary>
    public required MonitorCoverage Service { get; init; }

    /// <summary>The whole machine.</summary>
    public required MonitorCoverage System { get; init; }

    /// <summary>The RabbitMQ container.</summary>
    public required MonitorCoverage RabbitMq { get; init; }

    /// <summary>The PostgreSQL container.</summary>
    public required MonitorCoverage Postgres { get; init; }
}
