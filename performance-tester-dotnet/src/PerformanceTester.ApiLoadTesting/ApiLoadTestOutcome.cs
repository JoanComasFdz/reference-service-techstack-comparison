using Dunet;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// How a load test that ran ended: it ran for its whole duration, or a virtual user aborted it.
/// </summary>
[Union]
public partial record ApiLoadTestOutcome
{
    /// <summary>k6 ran for the whole duration.</summary>
    partial record Completed;

    /// <summary>
    /// A virtual user saw as many failed requests in a row as the limit and aborted the test. The metrics cover the
    /// requests made until then.
    /// </summary>
    partial record Aborted(string Reason);
}
