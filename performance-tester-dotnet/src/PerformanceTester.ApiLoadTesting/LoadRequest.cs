using Dunet;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// What each virtual user sends in its loop, and what counts as success.
/// </summary>
[Union]
public partial record LoadRequest
{
    /// <summary>
    /// The read path: <c>GET</c> <paramref name="Url"/> (the service's <c>/kpi</c>), expecting <c>200</c>.
    /// </summary>
    partial record Read(TargetUrl Url);

    /// <summary>
    /// The write path: <c>POST</c> a new <c>instrument.status.changed</c> CloudEvent to <paramref name="Url"/> (the
    /// service's <c>/instrument-status</c>), expecting <c>201</c> and a body with the stored row's numeric <c>id</c>.
    /// </summary>
    partial record Write(TargetUrl Url);

    /// <summary>The endpoint the request goes to.</summary>
    public TargetUrl Target => Match(read => read.Url, write => write.Url);

    /// <summary>The HTTP method: <c>GET</c> to read, <c>POST</c> to write.</summary>
    public string Method => Match(read => "GET", write => "POST");
}
