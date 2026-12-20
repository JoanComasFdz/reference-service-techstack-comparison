namespace PerformanceTester.Infrastructure.Hosting;

/// <summary>What <see cref="DeferredStart{TRequest}.Request"/> did with a request.</summary>
public enum DeferredStartOutcome
{
    /// <summary>The service runs this request.</summary>
    Accepted,

    /// <summary>An earlier request was accepted; this one is ignored.</summary>
    AlreadyRequested,

    /// <summary>The host stopped before any request: the service will never run.</summary>
    HostStopped,
}
