using PerformanceTester.ApiLoadTesting;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;

namespace PerformanceTester.Orchestration;

/// <summary>
/// One of the service's APIs, as a profile describes it: how to call it, and what its answer must be to count as a
/// success. The run calls it on the service's port (<see cref="ToApiCall"/>).
/// </summary>
/// <param name="Method">The HTTP method, such as <c>GET</c>.</param>
/// <param name="Path">Where the API is on the service, such as <c>/kpi</c>.</param>
/// <param name="Body">The body of each call, rendered for each one; none for a call without a body.</param>
/// <param name="Status">The status the answer must have.</param>
/// <param name="IntegerField">A field of the JSON answer that must hold a whole number too; none to check only the status.</param>
public sealed record ApiEndpoint(
    HttpMethod Method,
    ApiPath Path,
    Option<PayloadTemplate> Body,
    ExpectedStatus Status,
    Option<ResponseField> IntegerField)
{
    /// <summary>The call the API test makes: this endpoint on <paramref name="port"/> of <c>localhost</c>.</summary>
    public ApiCall ToApiCall(Port port)
    {
        // A localhost URL with a valid port and a path that starts with / is a valid absolute URL.
        var url = TargetUrl.Parse($"http://localhost:{port.Value}{Path.Value}").OrThrow();
        return new ApiCall(Method, url, Body, Status, IntegerField);
    }
}
