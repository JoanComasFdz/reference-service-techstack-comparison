namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Grid configuration.
/// </summary>
internal sealed record GridConfig
{
    /// <summary>
    /// Default grid configuration.
    /// </summary>
    public static readonly GridConfig Default = new();

    /// <summary>
    /// Grid line color hex code.
    /// </summary>
    public string LineColorHex { get; init; } = "#cccccc";

    /// <summary>
    /// Grid line alpha (0-1).
    /// </summary>
    public double LineAlpha { get; init; } = 0.3;
}
