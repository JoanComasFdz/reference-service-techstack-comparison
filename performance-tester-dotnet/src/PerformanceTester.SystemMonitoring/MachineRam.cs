namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// RAM hardware information.
/// </summary>
public sealed record MachineRam
{
    /// <summary>
    /// The total capacity in GB (GiB), rounded to two decimals; 0 when it couldn't be read.
    /// </summary>
    public required double TotalGb { get; init; }

    /// <summary>
    /// The speed ("5200 MHz"), or null when it isn't known (Linux only knows it under WSL2, from the Windows host).
    /// </summary>
    public string? Speed { get; init; }

    /// <summary>
    /// RAM type (e.g., "DDR4", "DDR5"), or null if not available.
    /// </summary>
    public string? Type { get; init; }

    /// <summary>
    /// RAM manufacturer (e.g., "G.Skill"), or null if not available.
    /// </summary>
    public string? Manufacturer { get; init; }
}
