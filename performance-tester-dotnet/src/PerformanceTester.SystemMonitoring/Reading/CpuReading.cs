using Dunet;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// What the system reports about its CPU: counters to compare with the previous reading (Linux, macOS), or a load
/// already computed by the operating system (Windows).
/// </summary>
[Union]
internal partial record CpuReading
{
    /// <summary>
    /// Counters from <c>/proc/stat</c> or the Mach host statistics; the percentage is the change since the previous
    /// counters.
    /// </summary>
    partial record Counters(CpuCounters Value);

    /// <summary>A load percentage from <c>Win32_Processor.LoadPercentage</c>, averaged over the processors.</summary>
    partial record Percent(double Value);
}
