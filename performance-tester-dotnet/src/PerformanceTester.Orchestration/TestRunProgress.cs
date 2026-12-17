using Dunet;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// What happens during a test run, reported to the progress callback passed to <see cref="Orchestrator.RunAsync"/>.
/// </summary>
[Union]
public partial record TestRunProgress
{
    /// <summary>A phase started.</summary>
    partial record PhaseStarted(TestPhase Phase, string Message);

    /// <summary>During the event test: the events consumed so far. At most every 200 ms.</summary>
    partial record EventsConsumed(EventCount Received, EventCount Expected);

    /// <summary>During the API test: the requests made so far. At most every 500 ms.</summary>
    partial record ApiRequestsCounted(TimeSpan Elapsed, LoadDuration Duration, RequestCount Requests);

    /// <summary>
    /// A phase completed. The event test reports it twice: when the last event is consumed, and with the rate once the
    /// publisher has finished too.
    /// </summary>
    partial record PhaseCompleted(TestPhase Phase, string Message);

    /// <summary>
    /// A phase failed, and the run stops; or the API test was aborted after consecutive failures, and the run goes on
    /// with what it measured.
    /// </summary>
    partial record PhaseFailed(TestPhase Phase, string Message);
}
