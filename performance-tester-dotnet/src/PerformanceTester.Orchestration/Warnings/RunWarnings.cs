using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Cpu;
using PerformanceTester.Orchestration.Events;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Orchestration.Warnings;

/// <summary>What a measured run's user should know about it, from what its phases produced. Pure.</summary>
internal static class RunWarnings
{
    /// <summary>
    /// Every warning for <paramref name="run"/>, in the order of its phases: a coarse CPU time, events the service
    /// didn't store, and k6 lines that couldn't be read; then each monitor that stopped on its own.
    /// </summary>
    public static IReadOnlyList<RunWarning> Find(
        RunResult run,
        EventCount eventCount,
        TimeSpan cpuResolution,
        MonitoredContainers containers)
    {
        var stops = run.Samples.Stops;
        var rabbitMqStop = stops.FindContainerStop(containers.RabbitMq);
        var postgresStop = stops.FindContainerStop(containers.Postgres);
        IReadOnlyList<Option<RunWarning>> found =
        [
            FindCoarseCpuTime("Event test", run.EventTest.CpuTime, cpuResolution),
            FindEventsNotStored(run.EventTest.StoredRows, eventCount),
            FindCoarseCpuTime("API test", run.ApiTest.CpuTime, cpuResolution),
            FindUnreadableLines("API test", run.ApiTest.Result.UnreadableLines),
            FindCoarseCpuTime("Write API test", run.WriteApiTest.Api.CpuTime, cpuResolution),
            FindUnreadableLines("Write API test", run.WriteApiTest.Api.Result.UnreadableLines),
            FindMonitoringIncomplete("service", stops.Service),
            FindMonitoringIncomplete("system", stops.System),
            FindMonitoringIncomplete($"container {containers.RabbitMq}", rabbitMqStop),
            FindMonitoringIncomplete($"container {containers.Postgres}", postgresStop),
        ];
        return found.Choose(warning => warning).ToList();
    }

    /// <summary>A warning when <paramref name="cpuTime"/> spans too few steps of <paramref name="resolution"/>.</summary>
    public static Option<RunWarning> FindCoarseCpuTime(string test, TimeSpan cpuTime, TimeSpan resolution)
    {
        var coarse = CpuClockSteps.FindCoarse(cpuTime, resolution);
        return coarse.Select<CoarseCpuTime, RunWarning>(found =>
            new RunWarning.CpuTimeCoarse(test, found.Steps, resolution.TotalMilliseconds, found.ErrorPercent));
    }

    /// <summary>A warning when the service stored a row count other than <paramref name="eventCount"/>.</summary>
    public static Option<RunWarning> FindEventsNotStored(RowCount storedRows, EventCount eventCount)
    {
        var complete = StoredEvents.IsComplete(storedRows, eventCount);
        if (complete)
        {
            return new Option<RunWarning>.None();
        }

        var notStored = new RunWarning.EventsNotAllStored(storedRows.Value, eventCount.Value);
        return new Option<RunWarning>.Some(notStored);
    }

    /// <summary>A warning when some of k6's lines couldn't be read.</summary>
    public static Option<RunWarning> FindUnreadableLines(string test, LineCount unreadableLines)
    {
        if (unreadableLines.Value == 0)
        {
            return new Option<RunWarning>.None();
        }

        var unreadable = new RunWarning.K6LinesUnreadable(test, unreadableLines.Value);
        return new Option<RunWarning>.Some(unreadable);
    }

    /// <summary>A warning when <paramref name="monitor"/> stopped on its own, with why.</summary>
    public static Option<RunWarning> FindMonitoringIncomplete(string monitor, Option<string> stopReason) =>
        stopReason.Select<string, RunWarning>(reason => new RunWarning.MonitoringIncomplete(monitor, reason));
}
