using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// Statistical summary of a resource metric (CPU or memory).
/// </summary>
internal sealed record ResourceSummary
{
    /// <summary>
    /// Average value.
    /// </summary>
    public required double Avg { get; init; }

    /// <summary>
    /// Minimum value.
    /// </summary>
    public required double Min { get; init; }

    /// <summary>
    /// Maximum value.
    /// </summary>
    public required double Max { get; init; }

    /// <summary>
    /// Most common value (mode) - rounded to nearest integer.
    /// </summary>
    public required int Mode { get; init; }

    /// <summary>
    /// Unit of measurement (e.g., "%", "MB").
    /// </summary>
    public required string Unit { get; init; }
}
