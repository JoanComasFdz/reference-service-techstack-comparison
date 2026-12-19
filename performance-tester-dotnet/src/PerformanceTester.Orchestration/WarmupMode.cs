namespace PerformanceTester.Orchestration;

/// <summary>
/// How the warmup decides when it has done enough.
/// </summary>
public enum WarmupMode
{
    /// <summary>
    /// Stops each part of the warmup (events, read API, write API) once its rate has stopped improving, or at its
    /// limit. See <see cref="Warmup.SteadyRate"/>.
    /// </summary>
    UntilSteady,

    /// <summary>Always runs the whole warmup: exactly the configured events and API calls.</summary>
    Fixed,
}
