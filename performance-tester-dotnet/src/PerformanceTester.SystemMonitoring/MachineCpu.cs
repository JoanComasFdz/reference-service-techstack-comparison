using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// CPU hardware information.
/// </summary>
public sealed record MachineCpu
{
    /// <summary>
    /// CPU model name (e.g., "AMD Ryzen 9 7950X 16-Core Processor").
    /// </summary>
    public required string Model { get; init; }

    /// <summary>
    /// The logical processors (threads) the runtime sees.
    /// </summary>
    public required int LogicalProcessors { get; init; }

    /// <summary>
    /// On Linux, the CPU packages (sockets): 1 on most machines, 2 or more on servers. On Windows, the first
    /// processor's cores, as WMI's <c>NumberOfCores</c> gives them.
    /// </summary>
    public required int PhysicalProcessors { get; init; }

    /// <summary>
    /// The speed in MHz, or none when it isn't known: on Linux the first processor's current speed, on Windows the
    /// maximum.
    /// </summary>
    public Option<double> SpeedMhz { get; init; } = new Option<double>.None();
}
