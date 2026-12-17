using System.ComponentModel;
using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// What the shell observed about the monitored process on one step of the sampling loop.
/// </summary>
[Union]
internal partial record Observation
{
    /// <summary>The process is running.</summary>
    /// <param name="Cpu">CPU time used so far, and when it was read.</param>
    /// <param name="Memory">Working set.</param>
    /// <param name="ThreadCount">Number of threads.</param>
    partial record Running(CpuSample Cpu, MemoryMB Memory, ThreadCount ThreadCount);

    /// <summary>The process has exited.</summary>
    partial record Exited;

    /// <summary>The operating system refused to read the process (for example, access denied).</summary>
    /// <param name="Error">The error the operating system returned.</param>
    partial record Unreadable(Win32Exception Error);

    /// <summary>The host is stopping; the wait for the next tick was cancelled.</summary>
    partial record Cancelled;
}
