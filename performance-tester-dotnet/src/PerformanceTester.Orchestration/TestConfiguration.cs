using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// Configuration for a complete performance test run.
/// </summary>
/// <param name="EventCount">Number of events to publish and consume</param>
/// <param name="ApiDuration">Duration of each API load test, read and write: at least 1 ms</param>
/// <param name="ApiWorkers">Number of concurrent API workers (k6 virtual users), in each API load test: 1 to 1,000</param>
/// <param name="InactivityTimeout">Timeout for consumer inactivity, parsed from duration string (e.g., 120s, 2m)</param>
/// <param name="WarmupEventCount">Most events the warmup publishes (0-100,000); all of them with <see cref="WarmupMode.Fixed"/></param>
/// <param name="WarmupApiCallCount">Most HTTP calls the warmup makes to each API (0-200,000); all of them with <see cref="WarmupMode.Fixed"/></param>
/// <param name="WarmupInactivityTimeout">Timeout for consumer inactivity during warmup, parsed from duration string (e.g., 30s, 1m)</param>
/// <param name="ServicePort">Port where service is running (1-65535)</param>
/// <param name="DatabaseName">PostgreSQL database name for the service (non-empty)</param>
/// <param name="ResultsFolder">Directory to save test results (may be created if it doesn't exist)</param>
/// <param name="RabbitMqContainerName">Name of RabbitMQ Docker container (non-empty)</param>
/// <param name="PostgresContainerName">Name of PostgreSQL Docker container (non-empty)</param>
/// <param name="MaxConsecutiveApiFailures">Maximum consecutive API failures before aborting load test (0 never aborts)</param>
/// <param name="WarmupMode">Whether the warmup stops once its rate is steady (default) or always runs to its limits</param>
public record TestConfiguration(
    EventCount EventCount,
    LoadDuration ApiDuration,
    VirtualUsers ApiWorkers,
    Port ServicePort,
    WarmupEventsCount WarmupEventCount,
    WarmupApiCallsCount WarmupApiCallCount,
    DatabaseName DatabaseName,
    ResultsOutputFolder ResultsFolder,
    RabbitMqContainerName RabbitMqContainerName,
    PostgresContainerName PostgresContainerName,
    InactivityTimeout InactivityTimeout,
    InactivityTimeout WarmupInactivityTimeout,
    ConsecutiveFailureLimit MaxConsecutiveApiFailures,
    WarmupMode WarmupMode = WarmupMode.UntilSteady)
{
    /// <summary>
    /// The endpoint the API load test calls: <c>/kpi</c> on the service's port.
    /// </summary>
    // A localhost URL with a valid port is a valid absolute URL.
    public TargetUrl ApiUrl => TargetUrl.Parse($"http://localhost:{ServicePort.Value}/kpi").OrThrow();

    /// <summary>
    /// The endpoint the write API load test posts to: <c>/instrument-status</c> on the service's port.
    /// </summary>
    // A localhost URL with a valid port is a valid absolute URL.
    public TargetUrl WriteApiUrl => TargetUrl.Parse($"http://localhost:{ServicePort.Value}/instrument-status").OrThrow();
}
