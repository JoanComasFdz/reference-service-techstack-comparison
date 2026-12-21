using Dunet;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// One measurement k6 wrote to its JSON output, of the three metrics the load test uses. A request's points carry
/// k6's <c>expected_response</c> tag: whether its status was one the script expects (see <see cref="K6Script"/>).
/// </summary>
[Union]
internal partial record K6Point
{
    /// <summary>
    /// <c>http_reqs</c>: a request was made, and whether it succeeded. k6 writes one point, of value 1, per request.
    /// </summary>
    partial record RequestMade(DateTimeOffset Time, bool Succeeded);

    /// <summary><c>http_req_duration</c>: how long a request took, and whether it succeeded.</summary>
    partial record RequestTimed(DateTimeOffset Time, double Milliseconds, bool Succeeded);

    /// <summary><c>vus</c>: how many virtual users were active. k6 writes one point a second.</summary>
    partial record VirtualUsersSampled(DateTimeOffset Time, int Count);
}
