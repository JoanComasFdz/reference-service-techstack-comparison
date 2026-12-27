using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Complete test report aggregating all metrics and configuration.
/// </summary>
public sealed record TestReport
{
    /// <summary>
    /// Test execution timestamp (UTC).
    /// </summary>
    public required DateTime TestDate { get; init; }

    /// <summary>
    /// Total test runtime in seconds: from the start of Setup until the monitors stopped, right after the write API test
    /// (in reports written before 27 Dec 2026, until the end of the write API test, a few milliseconds earlier).
    /// </summary>
    public required double TotalRuntimeSeconds { get; init; }

    /// <summary>
    /// Phase timing information (start/end timestamps for each phase).
    /// </summary>
    public required PhaseTimestamps PhaseTimestamps { get; init; }

    /// <summary>
    /// Monitored process information.
    /// </summary>
    public required MonitoredProcess MonitoredProcess { get; init; }

    /// <summary>
    /// System hardware and OS information.
    /// </summary>
    public required SystemInfo System { get; init; }

    /// <summary>
    /// Test configuration (event count, API duration, etc.).
    /// </summary>
    public required ReportConfiguration Configuration { get; init; }

    /// <summary>
    /// The tester that measured the run: its version and, when it was built from a git checkout, the commit after a
    /// <c>+</c> ("1.0.0+f817ba8c…"). Null in a report written before it was recorded.
    /// </summary>
    public string? TesterVersion { get; init; }

    /// <summary>
    /// Aggregated test results (throughput, resource usage).
    /// </summary>
    public required TestResults Results { get; init; }

    /// <summary>
    /// The figures computed from the run's measurements when the test ended: what the comparison ranks and the chart
    /// shows. Null in a report written before they were stored; such a report shows only its stored throughputs.
    /// </summary>
    public RunSummary? Summary { get; init; }

    /// <summary>
    /// How completely each monitor sampled the measured window, computed when the test ended. Null in a report written
    /// before it was recorded; such a report isn't checked.
    /// </summary>
    public MonitoringCoverage? Monitoring { get; init; }

    // Sample Data Collections (from Phase 2 monitoring)

    /// <summary>
    /// Event throughput samples collected during Phase 2 (consume).
    /// One per window of at least 500 ms of events.
    /// </summary>
    public IReadOnlyList<ThroughputMetricSample> EventsThroughputSamples { get; init; } = Array.Empty<ThroughputMetricSample>();

    /// <summary>
    /// API throughput samples collected during Phase 3 (API load test), of the successful requests.
    /// One each time k6 counts its virtual users, about once a second.
    /// </summary>
    public IReadOnlyList<ThroughputMetricSample> ApiThroughputSamples { get; init; } = Array.Empty<ThroughputMetricSample>();

    /// <summary>
    /// Write API throughput samples collected during Phase 4 (write API load test), of the successful requests.
    /// One each time k6 counts its virtual users, about once a second. Empty in a report from before the write test.
    /// </summary>
    public IReadOnlyList<ThroughputMetricSample> WriteApiThroughputSamples { get; init; } = Array.Empty<ThroughputMetricSample>();

    /// <summary>
    /// Process resource samples for the monitored service.
    /// Sampling interval: 500ms.
    /// Includes threads field and uses memory_rss_mb.
    /// </summary>
    public IReadOnlyList<ProcessResourceSample> ProcessResourceSamples { get; init; } = Array.Empty<ProcessResourceSample>();

    /// <summary>
    /// System-wide resource samples (all processes).
    /// Sampling interval: 500ms.
    /// Contains extended memory metrics: used, total, and percent.
    /// </summary>
    public IReadOnlyList<SystemResourceSample> SystemResourceSamples { get; init; } = Array.Empty<SystemResourceSample>();

    /// <summary>
    /// RabbitMQ container resource samples.
    /// Samples arrive at Docker's push rate (event-driven).
    /// </summary>
    public IReadOnlyList<ContainerResourceSample> RabbitMqResourceSamples { get; init; } = Array.Empty<ContainerResourceSample>();

    /// <summary>
    /// RabbitMQ container information (name and ID).
    /// </summary>
    public ContainerInfo? RabbitMqContainerInfo { get; init; }

    /// <summary>
    /// PostgreSQL container resource samples.
    /// Samples arrive at Docker's push rate (event-driven).
    /// </summary>
    public IReadOnlyList<ContainerResourceSample> PostgresResourceSamples { get; init; } = Array.Empty<ContainerResourceSample>();

    /// <summary>
    /// PostgreSQL container information (name and ID).
    /// </summary>
    public ContainerInfo? PostgresContainerInfo { get; init; }
}
