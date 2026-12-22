using System.Diagnostics;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// A child process that keeps exactly one core busy until it is disposed: a shell spinning in an empty loop, on one
/// thread. A monitor of it should read about 100 % CPU, and its CPU time should grow as fast as the clock.
/// </summary>
public sealed class OneBusyCore : IDisposable
{
    private readonly Process _process;

    private OneBusyCore(Process process)
    {
        _process = process;
    }

    /// <summary>The process's id.</summary>
    public ProcessId ProcessId => ProcessId.Parse(_process.Id).OrThrow();

    /// <summary>Starts the spinning process.</summary>
    public static OneBusyCore Start()
    {
        var startInfo = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("powershell", "-NoProfile -Command \"while ($true) { }\"")
            : new ProcessStartInfo("/bin/sh", "-c \"while :; do :; done\"");
        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;
        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Couldn't start the busy process");
        return new OneBusyCore(process);
    }

    public void Dispose()
    {
        _process.Kill(entireProcessTree: true);
        _process.WaitForExit();
        _process.Dispose();
    }
}
