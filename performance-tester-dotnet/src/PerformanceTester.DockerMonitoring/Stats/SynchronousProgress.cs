namespace PerformanceTester.DockerMonitoring.Stats;

/// <summary>
/// An <see cref="IProgress{T}"/> that runs <c>report</c> on the reporting thread, as each value is reported.
/// Unlike <see cref="Progress{T}"/>, it does not post to a synchronization context or the thread pool, so values
/// arrive in the order they were reported and none is still pending once the reporter has finished.
/// </summary>
/// <typeparam name="T">The type of the reported values.</typeparam>
internal sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
{
    /// <inheritdoc/>
    public void Report(T value) => report(value);
}
