using Dunet;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// What was read from the operating system about a monitored process on one tick.
/// </summary>
[Union]
internal partial record ProcessReading
{
    /// <summary>The process is running.</summary>
    /// <param name="Cpu">CPU time used so far, and when it was read.</param>
    /// <param name="WorkingSetBytes">Working set in bytes.</param>
    /// <param name="ThreadCount">Number of threads.</param>
    partial record Running(CpuSample Cpu, long WorkingSetBytes, int ThreadCount);

    /// <summary>The process has exited.</summary>
    partial record Exited;

    /// <summary>Reading the process failed for another reason; sampling goes on.</summary>
    /// <param name="Error">What went wrong.</param>
    partial record Unreadable(Exception Error);
}
