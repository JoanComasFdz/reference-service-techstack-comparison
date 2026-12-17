namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Font configuration for chart elements.
/// </summary>
internal sealed record FontConfig
{
    /// <summary>
    /// Default chart font (DejaVu Sans for cross-platform consistency).
    /// </summary>
    public static readonly FontConfig Default = new();

    /// <summary>
    /// Font family name.
    /// </summary>
    public string FontName { get; init; } = "DejaVu Sans";

    /// <summary>
    /// Title font size in pixels.
    /// </summary>
    public float TitleFontSize { get; init; } = 36f;

    /// <summary>
    /// Axis label font size in pixels.
    /// </summary>
    public float AxisLabelFontSize { get; init; } = 26f;

    /// <summary>
    /// Legend font size in pixels.
    /// </summary>
    public float LegendFontSize { get; init; } = 22f;

    /// <summary>
    /// Phase label font size in pixels.
    /// </summary>
    public float PhaseLabelFontSize { get; init; } = 22f;
}
