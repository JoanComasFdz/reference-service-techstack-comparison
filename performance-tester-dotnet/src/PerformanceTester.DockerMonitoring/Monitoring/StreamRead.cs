using Dunet;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// What reading the stats stream gave: in <see cref="ConnectionState.Connecting"/> its first stats, in
/// <see cref="ConnectionState.Streaming"/> the next ones.
/// </summary>
[Union]
internal partial record StreamRead
{
    /// <summary>The stream delivered valid stats.</summary>
    partial record Received(DockerMetrics Metrics);

    /// <summary>The stream failed or ended; it is already closed.</summary>
    partial record Dropped(Option<Exception> Error);

    /// <summary>The recording is stopping; the stream is already closed.</summary>
    partial record Cancelled;
}
