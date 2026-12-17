using Dunet;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// What happens while <see cref="ApiLoadTester"/> runs a load test, reported to the progress callback passed to
/// <see cref="ApiLoadTester.RunAsync"/>.
/// </summary>
[Union]
public partial record ApiLoadTesterProgress
{
    /// <summary>k6 started, for <paramref name="Duration"/>.</summary>
    partial record TestStarted(LoadDuration Duration);

    /// <summary>The requests made so far, and how many failed. Reported at most every 500 ms.</summary>
    partial record RequestsCounted(TimeSpan Elapsed, LoadDuration Duration, RequestCount Requests, RequestCount Failed);

    /// <summary>k6 exited, whatever the reason. The last event, unless the run was cancelled.</summary>
    partial record TestFinished(RequestCount Requests, RequestCount Failed);
}
