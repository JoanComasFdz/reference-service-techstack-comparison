namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Collects the progress a <see cref="ProcessMonitor"/> reports, so tests can wait for a number
/// of samples instead of sleeping. Pass <see cref="Report"/> as the progress callback.
/// </summary>
public sealed class ProcessMonitorProgressAwaiter
{
    private readonly List<ProcessMonitorProgress> _received = [];
    private readonly Dictionary<int, TaskCompletionSource> _sampleCountAwaiters = [];
    private readonly Lock _lock = new();

    /// <summary>
    /// All progress received so far, in order.
    /// </summary>
    public IReadOnlyList<ProcessMonitorProgress> Received
    {
        get
        {
            lock (_lock)
            {
                return [.. _received];
            }
        }
    }

    /// <summary>
    /// The highest sample count reported so far.
    /// </summary>
    public int SampleCount
    {
        get
        {
            lock (_lock)
            {
                return HighestSampleCount();
            }
        }
    }

    /// <summary>
    /// Waits until at least <paramref name="minimumSampleCount"/> samples have been collected.
    /// </summary>
    /// <exception cref="TimeoutException">When the count is not reached within <paramref name="timeout"/> (default 30 s).</exception>
    public async Task WaitForSampleCountAsync(int minimumSampleCount, TimeSpan? timeout = null)
    {
        var effectiveTimeout = timeout ?? TimeSpan.FromSeconds(30);
        TaskCompletionSource awaiter;

        lock (_lock)
        {
            if (HighestSampleCount() >= minimumSampleCount)
            {
                return;
            }

            if (!_sampleCountAwaiters.TryGetValue(minimumSampleCount, out awaiter!))
            {
                awaiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _sampleCountAwaiters[minimumSampleCount] = awaiter;
            }
        }

        using var cts = new CancellationTokenSource(effectiveTimeout);
        using var registration = cts.Token.Register(() =>
            awaiter.TrySetException(new TimeoutException(
                $"Timeout waiting for {minimumSampleCount} samples after {effectiveTimeout.TotalSeconds}s. " +
                $"Current count: {SampleCount}")));

        await awaiter.Task;
    }

    /// <summary>
    /// Records <paramref name="progress"/> and releases the waits it satisfies.
    /// </summary>
    public void Report(ProcessMonitorProgress progress)
    {
        lock (_lock)
        {
            _received.Add(progress);

            var count = HighestSampleCount();
            var reached = _sampleCountAwaiters.Keys.Where(minimum => minimum <= count).ToList();
            foreach (var minimum in reached)
            {
                _sampleCountAwaiters[minimum].TrySetResult();
                _sampleCountAwaiters.Remove(minimum);
            }
        }
    }

    private int HighestSampleCount() =>
        _received
            .Select(progress => progress.Match(
                monitoringRequested: _ => 0,
                firstSampleCollected: p => p.SampleCount.Value,
                sampleCollected: p => p.SampleCount.Value,
                processNotFound: _ => 0,
                processExited: _ => 0,
                monitoringStopped: _ => 0))
            .DefaultIfEmpty(0)
            .Max();
}
