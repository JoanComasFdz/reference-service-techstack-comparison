using PerformanceTester.Functional;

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
    /// The speed ("5200 MHz"), or none when it isn't known (Linux only knows it under WSL2, from the Windows host).
    /// </summary>
    public Option<string> Speed { get; init; } = new Option<string>.None();

    /// <summary>
    /// RAM type (e.g., "DDR4", "DDR5"), or none if not available.
    /// </summary>
    public Option<string> Type { get; init; } = new Option<string>.None();

    /// <summary>
    /// RAM manufacturer (e.g., "G.Skill"), or none if not available.
    /// </summary>
    public Option<string> Manufacturer { get; init; } = new Option<string>.None();
}
