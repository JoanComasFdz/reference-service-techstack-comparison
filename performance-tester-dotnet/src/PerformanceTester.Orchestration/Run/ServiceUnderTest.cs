using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What Setup found and opened: the service's process, the connection that consumes its events, and the one that
/// publishes to it; the service itself when the run started it, and the rows its seed file loads.
/// </summary>
/// <param name="Launched">The service, when the profile has the run start it; none: it was running already.</param>
/// <param name="SeededRows">The rows the database holds right after it is emptied and seeded: zero without a seed file.</param>
internal sealed record ServiceUnderTest(
    ProcessId ProcessId,
    ConsumerConnection Consumer,
    PublisherConnection Publisher,
    Option<RunningService> Launched,
    RowCount SeededRows);
