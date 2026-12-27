using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Hardware;

/// <summary>
/// What the report says about a part that couldn't be detected. The report is still written: a run's measurements
/// matter more than its machine's description.
/// </summary>
internal static class Undetected
{
    /// <summary>The model the report shows when it isn't known.</summary>
    public const string CpuModel = "Unknown CPU";

    /// <summary>The name the report shows for a disk without one.</summary>
    public const string DiskName = "Unknown Disk";

    /// <summary>RAM whose size couldn't be read: the report leaves it out, unknown.</summary>
    public static Option<MachineRam> Ram { get; } = new Option<MachineRam>.None();

    /// <summary>
    /// A CPU nothing could be read about: its model unknown, one package, the logical processors the runtime sees.
    /// </summary>
    public static MachineCpu BuildCpu(int logicalProcessors) => new()
    {
        Model = CpuModel,
        LogicalProcessors = logicalProcessors,
        PhysicalProcessors = 1,
    };
}
