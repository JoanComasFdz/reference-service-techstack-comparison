using Dunet;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// One measurement k6 wrote to its JSON output, of the four metrics the load test uses.
/// </summary>
[Union]
internal partial record K6Point
{
    /// <summary><c>http_reqs</c>: a request was made. k6 writes one point, of value 1, per request.</summary>
    partial record RequestMade(DateTimeOffset Time);

    /// <summary><c>http_req_duration</c>: how long a request took.</summary>
    partial record RequestTimed(DateTimeOffset Time, double Milliseconds);

    /// <summary><c>http_req_failed</c>: whether a request failed.</summary>
    partial record RequestChecked(DateTimeOffset Time, bool Failed);

    /// <summary><c>vus</c>: how many virtual users were active. k6 writes one point a second.</summary>
    partial record VirtualUsersSampled(DateTimeOffset Time, int Count);
}
