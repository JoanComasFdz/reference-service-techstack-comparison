namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Combined chart configuration.
/// </summary>
internal sealed record ChartConfig
{
    /// <summary>
    /// Default chart configuration.
    /// </summary>
    public static readonly ChartConfig Default = new();

    /// <summary>
    /// Font settings.
    /// </summary>
    public FontConfig Font { get; init; } = FontConfig.Default;

    /// <summary>
    /// Line styling settings.
    /// </summary>
    public LineConfig Line { get; init; } = LineConfig.Default;

    /// <summary>
    /// Plot dimension settings.
    /// </summary>
    public PlotDimensions Dimensions { get; init; } = PlotDimensions.Default;

    /// <summary>
    /// Grid settings.
    /// </summary>
    public GridConfig Grid { get; init; } = GridConfig.Default;
}
