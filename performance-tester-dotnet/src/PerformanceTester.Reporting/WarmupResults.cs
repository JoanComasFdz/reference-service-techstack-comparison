namespace PerformanceTester.Reporting;

/// <summary>
/// How much the warmup did before the measured test, how long each part took, and whether each part's rate was steady when it stopped (false
/// when it reached its limit first, or ran too few batches to tell).
/// </summary>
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
}
