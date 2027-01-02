using Dunet;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Which of a run's two API tests each virtual user runs in its loop, and the call it makes: the read test or the
/// write test.
/// </summary>
[Union]
public partial record LoadRequest
{
    /// <summary>The read test: <paramref name="Call"/>, such as <c>GET /kpi</c> expecting <c>200</c>.</summary>
    partial record Read(ApiCall Call);

    /// <summary>
    /// The write test: <paramref name="Call"/>, such as <c>POST /instrument-status</c> with a new event, expecting
    /// <c>201</c> and the stored row's numeric <c>id</c>.
    /// </summary>
    partial record Write(ApiCall Call);

    /// <summary>The endpoint the request goes to.</summary>
    public TargetUrl Target => ToApiCall().Url;

    /// <summary>The HTTP method, such as <c>GET</c>.</summary>
    public string Method => ToApiCall().Method.Method;

    /// <summary>The call the test makes.</summary>
    public ApiCall ToApiCall() => Match(read => read.Call, write => write.Call);
}
