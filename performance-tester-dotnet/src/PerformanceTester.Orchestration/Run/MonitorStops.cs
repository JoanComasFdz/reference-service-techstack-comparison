using System.Collections.Concurrent;
using PerformanceTester.DockerMonitoring;
using PerformanceTester.Functional;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// Why each monitor stopped on its own, from what the monitors report while they record: the service's process exited
/// or wasn't found, the machine couldn't be read, or a container's stats stream gave up. A monitor that is stopped at
/// the end of the run reports none of these. The first reason of each monitor is kept.
/// </summary>
/// <remarks>The monitors report from their own loops, so the reasons are kept thread-safe.</remarks>
internal sealed class MonitorStops
{
    private const string ServiceKey = "service";
    private const string SystemKey = "system";
    private readonly ConcurrentDictionary<string, string> _reasons = new(StringComparer.Ordinal);

    /// <summary>Keeps why the process monitor stopped, when <paramref name="progress"/> says it stopped on its own.</summary>
    public void Report(ProcessMonitorProgress progress)
    {
        if (progress is ProcessMonitorProgress.ProcessExited)
        {
            Keep(ServiceKey, "the process exited");
        }
        else if (progress is ProcessMonitorProgress.ProcessNotFound)
        {
            Keep(ServiceKey, "the process was not found");
        }
    }

    /// <summary>Keeps why the system monitor stopped, when <paramref name="progress"/> says it stopped on its own.</summary>
    public void Report(SystemMonitorProgress progress)
    {
        if (progress is SystemMonitorProgress.Failed failed)
        {
            Keep(SystemKey, $"the system couldn't be read: {failed.Reason}");
        }
    }

    /// <summary>Keeps why a container's monitor stopped, when <paramref name="progress"/> says it gave up.</summary>
    public void Report(DockerMonitorProgress progress)
    {
        if (progress is DockerMonitorProgress.Failed failed)
        {
            var key = ToContainerKey(failed.ContainerName.Value);
            Keep(key, $"Docker monitoring gave up: {failed.Reason}");
        }
    }

    /// <summary>Why the process monitor stopped on its own; none when it didn't.</summary>
    public Option<string> Service => FindReason(ServiceKey);

    /// <summary>Why the system monitor stopped on its own; none when it didn't.</summary>
    public Option<string> System => FindReason(SystemKey);

    /// <summary>Why the monitor of the container named <paramref name="containerName"/> gave up; none when it didn't.</summary>
    public Option<string> FindContainerStop(string containerName)
    {
        var key = ToContainerKey(containerName);
        return FindReason(key);
    }

    private static string ToContainerKey(string containerName) => $"container:{containerName}";

    private void Keep(string key, string reason) => _reasons.TryAdd(key, reason);

    private Option<string> FindReason(string key)
    {
        return _reasons.TryGetValue(key, out var reason)
            ? new Option<string>.Some(reason)
            : new Option<string>.None();
    }
}
