using PerformanceTester.ApiLoadTesting;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// Configuration for a complete performance test run.
/// </summary>
/// <param name="EventCount">Number of events to publish and consume</param>
/// <param name="Api">The API load tests' duration, workers and failure limit, read and write</param>
/// <param name="InactivityTimeout">Timeout for consumer inactivity, parsed from duration string (e.g., 120s, 2m)</param>
/// <param name="WarmupEventCount">Most events the warmup publishes (0-100,000); all of them with <see cref="WarmupMode.Fixed"/></param>
/// <param name="WarmupApiCallCount">Most HTTP calls the warmup makes to each API (0-200,000); all of them with <see cref="WarmupMode.Fixed"/></param>
/// <param name="WarmupInactivityTimeout">Timeout for consumer inactivity during warmup, parsed from duration string (e.g., 30s, 1m)</param>
/// <param name="ServicePort">Port where service is running (1-65535)</param>
/// <param name="DatabaseName">PostgreSQL database name for the service (non-empty)</param>
/// <param name="ResultsFolder">Directory to save test results (may be created if it doesn't exist)</param>
/// <param name="Containers">The RabbitMQ and PostgreSQL Docker containers to monitor</param>
/// <param name="Profile">What the run sends the service and waits for: its events and APIs (<see cref="ServiceProfile.Reference"/> for the reference services)</param>
/// <param name="WarmupMode">Whether the warmup stops once its rate is steady (default) or always runs to its limits</param>
public record TestConfiguration(
    EventCount EventCount,
    ApiSettings Api,
    Port ServicePort,
    WarmupEventsCount WarmupEventCount,
    WarmupApiCallsCount WarmupApiCallCount,
    DatabaseName DatabaseName,
    ResultsOutputFolder ResultsFolder,
    MonitoredContainers Containers,
    InactivityTimeout InactivityTimeout,
    InactivityTimeout WarmupInactivityTimeout,
    ServiceProfile Profile,
    WarmupMode WarmupMode = WarmupMode.UntilSteady)
{
    /// <summary>The call the read API test makes: the profile's read API on the service's port.</summary>
    internal ApiCall ReadCall => Profile.Read.ToApiCall(ServicePort);

    /// <summary>The call the write API test makes: the profile's write API on the service's port.</summary>
    internal ApiCall WriteCall => Profile.Write.ToApiCall(ServicePort);
}
