namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Plot dimension configuration.
/// </summary>
internal sealed record PlotDimensions
{
    /// <summary>
    /// Default plot dimensions.
    /// </summary>
    public static readonly PlotDimensions Default = new();

    /// <summary>
    /// Plot width in pixels.
    /// </summary>
    public int Width { get; init; } = 2400;

    /// <summary>
    /// Standard subplot height in pixels.
    /// </summary>
    public int Height { get; init; } = 480;

    /// <summary>
    /// Throughput plot height (taller for title and 3 legend items: events, read API, write API).
    /// </summary>
    public int ThroughputHeight { get; init; } = 900;

    /// <summary>
    /// Left padding in pixels.
    /// </summary>
    public int PaddingLeft { get; init; } = 100;

    /// <summary>
    /// Right padding in pixels (space for legend).
    /// </summary>
    public int PaddingRight { get; init; } = 480;

    /// <summary>
    /// Bottom padding in pixels.
    /// </summary>
    public int PaddingBottom { get; init; } = 50;

    /// <summary>
    /// Top padding for standard plots.
    /// </summary>
    public int PaddingTop { get; init; } = 50;

    /// <summary>
    /// Top padding for title plot (extra space for title).
    /// </summary>
    public int PaddingTopWithTitle { get; init; } = 100;
}
