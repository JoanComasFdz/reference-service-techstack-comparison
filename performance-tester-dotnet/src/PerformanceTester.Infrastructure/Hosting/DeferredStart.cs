using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Hosting;

/// <summary>
/// The handshake of a hosted service with a deferred start: the host starts the service, the service waits with
/// <see cref="WaitAsync"/>, and the first <see cref="Request"/> tells it what to do. A second request is refused, and
/// so is a request after the host stopped, so a caller never waits for a service that will never run.
/// </summary>
/// <typeparam name="TRequest">What the caller hands the service.</typeparam>
/// <remarks>Thread-safe: of concurrent requests, and of a request racing the host's stop, exactly one wins.</remarks>
public sealed class DeferredStart<TRequest>
{
    private const int Open = 0;
    private const int Requested = 1;
    private const int Stopped = 2;

    private readonly TaskCompletionSource<TRequest> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _state = Open;

    /// <summary>
    /// The request that was accepted, once <see cref="WaitAsync"/> may see it; <c>None</c> before that.
    /// </summary>
    public Option<TRequest> Current =>
        _request.Task.IsCompletedSuccessfully
            ? new Option<TRequest>.Some(_request.Task.Result)
            : new Option<TRequest>.None();

    /// <summary>
    /// Hands <paramref name="request"/> to the service, unless a request came first or the host stopped first.
    /// </summary>
    /// <param name="request">What the service should do.</param>
    /// <param name="onAccepted">
    /// Runs only when the request is accepted, before the service can see it, so what it reports comes before
    /// anything the service reports.
    /// </param>
    public DeferredStartOutcome Request(TRequest request, Action onAccepted)
    {
        var previous = Interlocked.CompareExchange(ref _state, Requested, Open);
        if (previous == Requested)
        {
            return DeferredStartOutcome.AlreadyRequested;
        }

        if (previous == Stopped)
        {
            return DeferredStartOutcome.HostStopped;
        }

        try
        {
            onAccepted();
        }
        finally
        {
            _request.TrySetResult(request);
        }

        return DeferredStartOutcome.Accepted;
    }

    /// <summary>
    /// Waits for the request. <c>None</c> when <paramref name="stoppingToken"/> is cancelled first: from then on every
    /// <see cref="Request"/> returns <see cref="DeferredStartOutcome.HostStopped"/>. A request accepted just before the
    /// stop is still returned, and the service should end it as stopped. Cancellation is a value here, not an
    /// exception.
    /// </summary>
    public async Task<Option<TRequest>> WaitAsync(CancellationToken stoppingToken)
    {
        await using var _ = stoppingToken.Register(Stop);
        return await _request.Task.AwaitAsOptionAsync();
    }

    private void Stop()
    {
        if (Interlocked.CompareExchange(ref _state, Stopped, Open) == Open)
        {
            _request.TrySetCanceled();
        }
    }
}
