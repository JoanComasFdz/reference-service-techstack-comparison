using Dunet;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// What opening the stats stream gave, in <see cref="ConnectionState.Connecting"/>.
/// </summary>
[Union]
internal partial record ConnectAttempt
{
    /// <summary>The stream is open and delivered its first valid stats.</summary>
    partial record Connected(IAsyncEnumerator<DockerMetrics> Stream, DockerMetrics First);

    /// <summary>The stream failed or ended before delivering any stats; it is already closed.</summary>
    partial record Dropped(Option<Exception> Error);

    /// <summary>The host is stopping; the stream is already closed.</summary>
    partial record Cancelled;
}
