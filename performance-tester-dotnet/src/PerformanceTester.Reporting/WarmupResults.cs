namespace PerformanceTester.Reporting;

/// <summary>
/// How much the warmup did before the measured test, how long each part took, whether each part's rate was steady when it stopped (false
/// when it reached its limit first, or ran too few batches to tell), and the time each part lost because the service wasn't yet at full
/// speed.
/// </summary>
/// <remarks>
/// A part's time lost is the time its batches took minus the time the same work takes at full speed (the median rate of its last 6
/// batches), ± its 95 % margin. It is null in a report written before it was recorded, and when the part ran too few batches to tell
/// what full speed is.
/// </remarks>
public sealed record WarmupResults
{
    /// <summary>
    /// How the warmup stopped: <c>until-steady</c> (each part stops once its rate is steady) or <c>fixed</c> (each
    /// part runs to its limit).
    /// </summary>
    public required string Mode { get; init; }

    /// <summary>
    /// Events published and consumed.
    /// </summary>
    public required int Events { get; init; }

    /// <summary>
    /// Whether the event rate was steady when the event warmup stopped.
    /// </summary>
    public required bool EventsSteady { get; init; }

    /// <summary>
    /// How long the event warmup took (its batches), in seconds.
    /// </summary>
    public required double EventsSeconds { get; init; }

    /// <summary>
    /// Calls to the read API (<c>GET /kpi</c>).
    /// </summary>
    public required int ApiCalls { get; init; }

    /// <summary>
    /// Whether the read API's rate was steady when its warmup stopped.
    /// </summary>
    public required bool ApiSteady { get; init; }

    /// <summary>
    /// How long the read API warmup took, in seconds.
    /// </summary>
    public required double ApiSeconds { get; init; }

    /// <summary>
    /// Calls to the write API (<c>POST /instrument-status</c>).
    /// </summary>
    public required int WriteApiCalls { get; init; }

    /// <summary>
    /// Whether the write API's rate was steady when its warmup stopped.
    /// </summary>
    public required bool WriteApiSteady { get; init; }

    /// <summary>
    /// How long the write API warmup took, in seconds.
    /// </summary>
    public required double WriteApiSeconds { get; init; }

    /// <summary>
    /// Seconds the event warmup lost because the service wasn't yet at full speed.
    /// </summary>
    public double? EventsLostSeconds { get; init; }

    /// <summary>
    /// The 95 % margin of <see cref="EventsLostSeconds"/>, in seconds.
    /// </summary>
    public double? EventsLostMarginSeconds { get; init; }

    /// <summary>
    /// The event warmup's batches, oldest first.
    /// </summary>
    public IReadOnlyList<WarmupBatchResult>? EventsBatches { get; init; }

    /// <summary>
    /// Seconds the read API warmup lost because the service wasn't yet at full speed.
    /// </summary>
    public double? ApiLostSeconds { get; init; }

    /// <summary>
    /// The 95 % margin of <see cref="ApiLostSeconds"/>, in seconds.
    /// </summary>
    public double? ApiLostMarginSeconds { get; init; }

    /// <summary>
    /// The read API warmup's batches, oldest first.
    /// </summary>
    public IReadOnlyList<WarmupBatchResult>? ApiBatches { get; init; }

    /// <summary>
    /// Seconds the write API warmup lost because the service wasn't yet at full speed.
    /// </summary>
    public double? WriteApiLostSeconds { get; init; }

    /// <summary>
    /// The 95 % margin of <see cref="WriteApiLostSeconds"/>, in seconds.
    /// </summary>
    public double? WriteApiLostMarginSeconds { get; init; }

    /// <summary>
    /// The write API warmup's batches, oldest first.
    /// </summary>
    public IReadOnlyList<WarmupBatchResult>? WriteApiBatches { get; init; }
}
