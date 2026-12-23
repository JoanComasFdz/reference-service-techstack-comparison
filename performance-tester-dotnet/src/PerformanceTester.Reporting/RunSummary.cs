namespace PerformanceTester.Reporting;

/// <summary>
/// The figures the comparison ranks and the chart shows, computed once from the run's measurements when the test ends,
/// and stored in the report: the comparison reads them, so the number in a run's file is the number that wins a medal.
/// </summary>
public sealed record RunSummary
{
    /// <summary>The consumed events.</summary>
    public required ThroughputSummary Events { get; init; }

    /// <summary>The read API test's successful requests.</summary>
    public required ThroughputSummary Api { get; init; }

    /// <summary>The write API test's successful requests.</summary>
    public required ThroughputSummary WriteApi { get; init; }

    /// <summary>
    /// How far the read API test's count of successful requests could be off: the same share of it as the margin of
    /// its rate (<see cref="ThroughputSummary.Margin"/>); null when that is unknown.
    /// </summary>
    public double? SuccessfulRequestsMargin { get; init; }

    /// <summary>The same for the write API test.</summary>
    public double? WriteApiSuccessfulRequestsMargin { get; init; }

    /// <summary>The service's CPU time per phase and per unit of work.</summary>
    public required CpuPerWork Cpu { get; init; }

    /// <summary>The service's process.</summary>
    public required ResourceUse Service { get; init; }

    /// <summary>The whole machine.</summary>
    public required ResourceUse System { get; init; }

    /// <summary>The RabbitMQ container.</summary>
    public required ResourceUse RabbitMq { get; init; }

    /// <summary>The PostgreSQL container.</summary>
    public required ResourceUse Postgres { get; init; }
}
