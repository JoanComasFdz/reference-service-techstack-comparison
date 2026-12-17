namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// Line styling configuration.
/// </summary>
internal sealed record LineConfig
{
    /// <summary>
    /// Default line configuration.
    /// </summary>
    public static readonly LineConfig Default = new();

    /// <summary>
    /// Primary data line width.
    /// </summary>
    public float PrimaryLineWidth { get; init; } = 4f;

    /// <summary>
    /// Average/reference line width.
    /// </summary>
    public float AverageLineWidth { get; init; } = 3f;

    /// <summary>
    /// Phase boundary line width.
    /// </summary>
    public float BoundaryLineWidth { get; init; } = 3f;

    /// <summary>
    /// Fill alpha for primary lines (0-1).
    /// </summary>
    public double PrimaryFillAlpha { get; init; } = 0.3;

    /// <summary>
    /// Fill alpha for secondary lines like RAM (0-1).
    /// </summary>
    public double SecondaryFillAlpha { get; init; } = 0.2;
}
