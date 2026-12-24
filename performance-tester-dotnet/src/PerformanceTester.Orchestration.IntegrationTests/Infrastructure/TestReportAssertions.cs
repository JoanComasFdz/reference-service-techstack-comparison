using JoanComasFdz.AssertingThat;
using PerformanceTester.Reporting;
using Xunit;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the report of a successful test run.
/// </summary>
public static class TestReportAssertions
{
    /// <summary>
    /// Asserts that all phases completed successfully.
    /// </summary>
    public static AssertingThat<TestReport> CompletedAllPhases(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;

        // Verify event test phases
        Assert.True(report.Results.Phase1Publish.DurationSeconds > 0,
            "Event publish phase should have duration");
        Assert.True(report.Results.Phase2Consume.DurationSeconds > 0,
            "Event consume phase should have duration");
        Assert.NotEmpty(report.EventsThroughputSamples);

        // Verify API test phase
        Assert.True(report.Results.Phase3Api.DurationSeconds > 0,
            "API test phase should have duration");
        Assert.True(report.Results.Phase3Api.TotalRequests > 0);

        // Verify reporting phase
        Assert.NotNull(report.System);
        Assert.NotNull(report.MonitoredProcess);

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the publish, consume and API phases each ran for some time.
    /// </summary>
    public static AssertingThat<TestReport> RanEveryTestPhase(
        this AssertingThat<TestReport> assertingThat)
    {
        var results = assertingThat.InstanceToAssert.Results;
        Assert.True(results.Phase1Publish.DurationSeconds > 0, "Event publish phase should have run");
        Assert.True(results.Phase2Consume.DurationSeconds > 0, "Event consume phase should have run");
        Assert.True(results.Phase3Api.DurationSeconds > 0, "API phase should have run");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the report names the process it monitored.
    /// </summary>
    public static AssertingThat<TestReport> DiscoveredTheService(
        this AssertingThat<TestReport> assertingThat)
    {
        var process = assertingThat.InstanceToAssert.MonitoredProcess;
        Assert.NotNull(process);
        Assert.True(process.Pid > 0, "Service PID should be discovered");
        Assert.NotEmpty(process.Name);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the report describes the machine it ran on: OS, CPU and RAM.
    /// </summary>
    public static AssertingThat<TestReport> DescribesTheSystem(
        this AssertingThat<TestReport> assertingThat)
    {
        var system = assertingThat.InstanceToAssert.System;
        Assert.NotNull(system);
        Assert.NotEmpty(system.Os);
        Assert.NotNull(system.Cpu);
        Assert.True(system.Cpu.LogicalProcessors > 0, "CPU cores (LogicalProcessors) should be greater than 0");
        Assert.NotEmpty(system.Cpu.Model);
        Assert.NotNull(system.Ram);
        Assert.True(system.Ram.TotalGb > 0, "RAM totalGb should be greater than 0");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the report has a test date, a runtime, its configuration with <paramref name="expectedEventCount"/>
    /// events, and the results of the publish, consume and API phases.
    /// </summary>
    public static AssertingThat<TestReport> HasEveryRequiredField(
        this AssertingThat<TestReport> assertingThat,
        int expectedEventCount)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.True(report.TestDate > DateTime.MinValue, "TestDate should be a valid date greater than DateTime.MinValue");
        Assert.True(report.TotalRuntimeSeconds > 0, "TotalRuntimeSeconds should be greater than 0");
        Assert.NotNull(report.Configuration);
        Assert.Equal(expectedEventCount, report.Configuration.NumEvents);
        Assert.NotNull(report.Results);
        Assert.NotNull(report.Results.Phase1Publish);
        Assert.NotNull(report.Results.Phase2Consume);
        Assert.NotNull(report.Results.Phase3Api);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that <paramref name="expectedEventCount"/> events were published and consumed, with a positive throughput,
    /// and that throughput samples with valid timestamps were collected.
    /// </summary>
    public static AssertingThat<TestReport> PublishedAndConsumed(
        this AssertingThat<TestReport> assertingThat,
        int expectedEventCount)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.Equal(expectedEventCount, report.Configuration.NumEvents);
        Assert.True(report.Results.Phase1Publish.DurationSeconds > 0, "Event publish phase should have duration");
        Assert.True(report.Results.Phase1Publish.ThroughputEventsPerSec > 0, "Event publish throughput should be positive");
        Assert.True(report.Results.Phase2Consume.DurationSeconds > 0, "Event consume phase should have duration");
        Assert.True(report.Results.Phase2Consume.ThroughputEventsPerSec > 0, "Event consume throughput should be positive");
        Assert.NotEmpty(report.EventsThroughputSamples);
        Assert.All(report.EventsThroughputSamples, s => Assert.True(s.Timestamp > DateTime.MinValue,
            "All throughput samples should have valid timestamps"));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that consuming started before publishing ended, and that publishing finished first.
    /// </summary>
    public static AssertingThat<TestReport> ConsumedWhilePublishing(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.True(report.PhaseTimestamps.Phase2Start < report.PhaseTimestamps.Phase1End,
            "Consumer should start before publisher completes (concurrent execution)");
        Assert.True(report.Results.Phase1Publish.DurationSeconds < report.Results.Phase2Consume.DurationSeconds,
            "Publishing should complete faster than consuming");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that each phase ends after it starts, that publishing and consuming overlap, and that the API phase
    /// starts after consuming ends.
    /// </summary>
    public static AssertingThat<TestReport> HasChronologicalPhaseTimestamps(
        this AssertingThat<TestReport> assertingThat)
    {
        var timestamps = assertingThat.InstanceToAssert.PhaseTimestamps;
        Assert.True(timestamps.Phase1Start < timestamps.Phase1End,
            $"Phase1Start ({timestamps.Phase1Start:F3}s) should be less than Phase1End ({timestamps.Phase1End:F3}s)");
        Assert.True(timestamps.Phase2Start < timestamps.Phase2End,
            $"Phase2Start ({timestamps.Phase2Start:F3}s) should be less than Phase2End ({timestamps.Phase2End:F3}s)");
        Assert.True(timestamps.Phase3Start < timestamps.Phase3End,
            $"Phase3Start ({timestamps.Phase3Start:F3}s) should be less than Phase3End ({timestamps.Phase3End:F3}s)");
        Assert.True(timestamps.Phase2Start <= timestamps.Phase1End,
            $"Phase2Start ({timestamps.Phase2Start:F3}s) should be <= Phase1End ({timestamps.Phase1End:F3}s) indicating concurrent execution");
        Assert.True(timestamps.Phase3Start >= timestamps.Phase2End,
            $"Phase3Start ({timestamps.Phase3Start:F3}s) should be >= Phase2End ({timestamps.Phase2End:F3}s) indicating sequential execution");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that event throughput samples were collected, and that event and API throughput samples are in
    /// chronological order.
    /// </summary>
    public static AssertingThat<TestReport> HasChronologicalThroughputSamples(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.NotEmpty(report.EventsThroughputSamples);
        AssertChronological("EventsThroughputSamples", report.EventsThroughputSamples);
        AssertChronological("ApiThroughputSamples", report.ApiThroughputSamples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least two API throughput samples were collected, each strictly after the previous one and at
    /// most <paramref name="maxInterval"/> after it.
    /// </summary>
    public static AssertingThat<TestReport> SampledApiThroughputAtIntervalsOfAtMost(
        this AssertingThat<TestReport> assertingThat,
        TimeSpan maxInterval)
    {
        var samples = assertingThat.InstanceToAssert.ApiThroughputSamples;
        Assert.True(samples.Count >= 2, $"Expected at least 2 API throughput samples, but got {samples.Count}");
        for (var i = 1; i < samples.Count; i++)
        {
            var interval = samples[i].ElapsedSeconds - samples[i - 1].ElapsedSeconds;
            Assert.True(interval > 0,
                $"Interval {i} should be positive but was {interval:F3}s " +
                $"(sample[{i - 1}]={samples[i - 1].ElapsedSeconds:F3}s, sample[{i}]={samples[i].ElapsedSeconds:F3}s)");
            Assert.True(interval <= maxInterval.TotalSeconds,
                $"Interval {i} ({interval:F3}s) exceeds maximum reasonable interval of {maxInterval.TotalSeconds}s");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that resource samples were collected for the process, RabbitMQ and PostgreSQL.
    /// </summary>
    public static AssertingThat<TestReport> MonitoredEveryResource(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.NotEmpty(report.ProcessResourceSamples);
        Assert.NotEmpty(report.RabbitMqResourceSamples);
        Assert.NotEmpty(report.PostgresResourceSamples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that every resource sample (process, system, RabbitMQ, PostgreSQL) was taken while the run ran: no
    /// earlier than its start and no later than its end.
    /// </summary>
    public static AssertingThat<TestReport> SampledResourcesOnlyDuringTheRun(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        var process = report.ProcessResourceSamples.Select(sample => sample.ElapsedSeconds);
        var system = report.SystemResourceSamples.Select(sample => sample.ElapsedSeconds);
        var rabbitMq = report.RabbitMqResourceSamples.Select(sample => sample.ElapsedSeconds);
        var postgres = report.PostgresResourceSamples.Select(sample => sample.ElapsedSeconds);
        AssertDuringTheRun("ProcessResourceSample", process, report.TotalRuntimeSeconds);
        AssertDuringTheRun("SystemResourceSample", system, report.TotalRuntimeSeconds);
        AssertDuringTheRun("RabbitMqResourceSample", rabbitMq, report.TotalRuntimeSeconds);
        AssertDuringTheRun("PostgresResourceSample", postgres, report.TotalRuntimeSeconds);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the read API test served at most <paramref name="maximum"/> calls per second.
    /// </summary>
    public static AssertingThat<TestReport> ServedApiCallsPerSecondOfAtMost(
        this AssertingThat<TestReport> assertingThat,
        double maximum)
    {
        var callsPerSecond = assertingThat.InstanceToAssert.Results.Phase3Api.ThroughputCallsPerSec;
        Assert.True(callsPerSecond <= maximum, $"Expected at most {maximum:F2} API calls/s, got {callsPerSecond:F2}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the read API test served more than <paramref name="minimum"/> calls per second.
    /// </summary>
    public static AssertingThat<TestReport> ServedApiCallsPerSecondAbove(
        this AssertingThat<TestReport> assertingThat,
        double minimum)
    {
        var callsPerSecond = assertingThat.InstanceToAssert.Results.Phase3Api.ThroughputCallsPerSec;
        Assert.True(callsPerSecond > minimum, $"Expected more than {minimum:F2} API calls/s, got {callsPerSecond:F2}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the API load test made at least <paramref name="minimum"/> requests.
    /// </summary>
    public static AssertingThat<TestReport> MadeAtLeastApiRequests(
        this AssertingThat<TestReport> assertingThat,
        int minimum)
    {
        var totalRequests = assertingThat.InstanceToAssert.Results.Phase3Api.TotalRequests;
        Assert.True(totalRequests >= minimum, $"Expected at least {minimum} API requests, got {totalRequests}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that every API request succeeded, with a positive throughput and throughput samples.
    /// </summary>
    public static AssertingThat<TestReport> ServedEveryApiRequest(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.True(report.Results.Phase3Api.ThroughputCallsPerSec > 0, "API throughput should be positive");
        Assert.Equal(100.0, report.Results.Phase3Api.SuccessPercentage);
        Assert.Equal(0, report.Results.Phase3Api.ErrorCount);
        Assert.NotEmpty(report.ApiThroughputSamples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the service stored one row per event in the event test, and in the write API test one per successful
    /// write, plus at most the one each worker had in flight when k6 stopped (k6 doesn't count it).
    /// </summary>
    public static AssertingThat<TestReport> StoredEveryEventAndWrite(this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        var write = Assert.IsType<ApiResults>(report.Results.Phase4WriteApi);
        Assert.Equal(report.Configuration.NumEvents, report.Results.Phase2Consume.EventsStored);
        Assert.True(write.SuccessCount > 0, "The write API test should have written");
        var rows = Assert.IsType<int>(write.RowsStored);
        Assert.InRange(rows, write.SuccessCount, write.SuccessCount + report.Configuration.ApiConcurrentWorkers);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that every monitor sampled the whole measured window: each has samples in it, none stopped on its own, and
    /// none left more than 5 s without a sample (what the comparison tolerates).
    /// </summary>
    public static AssertingThat<TestReport> MonitoredTheWholeWindow(this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        var monitoring = Assert.IsType<MonitoringCoverage>(report.Monitoring);
        MonitorCoverage[] monitors = [monitoring.Service, monitoring.System, monitoring.RabbitMq, monitoring.Postgres];
        foreach (var coverage in monitors)
        {
            Assert.True(coverage.Samples > 0, "Every monitor should have sampled the measured window");
            Assert.Null(coverage.StopReason);
            Assert.InRange(coverage.LargestGapSeconds, 0, 5);
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the run paused (<see cref="Orchestrator.SettleTime"/>) between the event test and the read API test,
    /// and between the read and the write API test.
    /// </summary>
    public static AssertingThat<TestReport> PausedBetweenThePhases(this AssertingThat<TestReport> assertingThat)
    {
        var phases = assertingThat.InstanceToAssert.PhaseTimestamps;
        var settle = Orchestrator.SettleTime.TotalSeconds;
        var writeStart = Assert.IsType<double>(phases.Phase4Start);
        Assert.True(phases.Phase3Start - phases.Phase2End >= settle, "The read API test should start after the pause");
        Assert.True(writeStart - phases.Phase3End >= settle, "The write API test should start after the pause");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the report records that the service stored nothing: no row after the event test or the write test.
    /// </summary>
    public static AssertingThat<TestReport> RecordsThatNothingWasStored(this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.Equal(0, report.Results.Phase2Consume.EventsStored);
        Assert.Equal(0, report.Results.Phase4WriteApi?.RowsStored);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the report records <paramref name="rows"/> rows stored after the event test, fewer than its events:
    /// the service answered more than it stored.
    /// </summary>
    public static AssertingThat<TestReport> RecordsFewerRowsThanEvents(this AssertingThat<TestReport> assertingThat, int rows)
    {
        var report = assertingThat.InstanceToAssert;
        Assert.True(rows < report.Configuration.NumEvents, "The test should store fewer rows than events");
        Assert.Equal(rows, report.Results.Phase2Consume.EventsStored);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the events warmup didn't stop at the first check of its rate (two windows of six 500-event batches:
    /// 6,000 events), but ran until the rate was steady, and that it counted at least <paramref name="lostSeconds"/>
    /// lost before full speed, beyond its margin.
    /// </summary>
    public static AssertingThat<TestReport> WarmedUpEventsUntilSteady(this AssertingThat<TestReport> assertingThat, double lostSeconds)
    {
        var warmup = Assert.IsType<WarmupResults>(assertingThat.InstanceToAssert.Results.Phase0Warmup);
        const int firstCheck = 6000;
        Assert.True(warmup.EventsSteady, "The events warmup should end steady");
        Assert.True(warmup.Events > firstCheck, $"The events warmup should run past the first check ({firstCheck} events), but ran {warmup.Events}");
        var lost = Assert.IsType<double>(warmup.EventsLostSeconds);
        var margin = Assert.IsType<double>(warmup.EventsLostMarginSeconds);
        Assert.True(lost >= lostSeconds, $"The warmup should count at least {lostSeconds} s lost, but counted {lost:F2} s");
        Assert.True(lost > margin, $"The time lost ({lost:F2} s) should be beyond its margin ({margin:F2} s)");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that every API request succeeded.
    /// </summary>
    public static AssertingThat<TestReport> HasFullApiSuccessRate(
        this AssertingThat<TestReport> assertingThat)
    {
        Assert.Equal(100.0, assertingThat.InstanceToAssert.Results.Phase3Api.SuccessPercentage);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the API load test recorded at least one successful request.
    /// </summary>
    public static AssertingThat<TestReport> RecordedApiSuccesses(
        this AssertingThat<TestReport> assertingThat)
    {
        var successCount = assertingThat.InstanceToAssert.Results.Phase3Api.SuccessCount;
        Assert.True(successCount > 0, "Expected some successful API requests");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the API load test recorded at least one failed request.
    /// </summary>
    public static AssertingThat<TestReport> RecordedApiErrors(
        this AssertingThat<TestReport> assertingThat)
    {
        var errorCount = assertingThat.InstanceToAssert.Results.Phase3Api.ErrorCount;
        Assert.True(errorCount > 0, "Expected some failed API requests");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the share of failed API requests, in percent, is between <paramref name="min"/> and
    /// <paramref name="max"/>.
    /// </summary>
    public static AssertingThat<TestReport> HasApiErrorPercentageBetween(
        this AssertingThat<TestReport> assertingThat,
        double min,
        double max)
    {
        var errorPercentage = 100.0 - assertingThat.InstanceToAssert.Results.Phase3Api.SuccessPercentage;
        Assert.InRange(errorPercentage, min, max);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the API load test was aborted due to consecutive failures.
    /// </summary>
    public static AssertingThat<TestReport> ApiLoadTestWasAborted(
        this AssertingThat<TestReport> assertingThat,
        string expectedReasonContains)
    {
        var report = assertingThat.InstanceToAssert;

        Assert.True(report.Results.Phase3Api.WasAborted,
            "API load test should have been aborted");
        Assert.NotNull(report.Results.Phase3Api.AbortReason);
        Assert.Contains(expectedReasonContains, report.Results.Phase3Api.AbortReason!);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the API load test completed without abort.
    /// </summary>
    public static AssertingThat<TestReport> ApiLoadTestCompletedWithoutAbort(
        this AssertingThat<TestReport> assertingThat)
    {
        var report = assertingThat.InstanceToAssert;

        Assert.False(report.Results.Phase3Api.WasAborted,
            "API load test should not have been aborted");
        Assert.Null(report.Results.Phase3Api.AbortReason);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the write API test posted to <paramref name="expectedEndpoint"/> without errors or abort, and was
    /// reported apart from the read API test, with its own throughput samples.
    /// </summary>
    public static AssertingThat<TestReport> RanTheWriteApiTestAgainst(
        this AssertingThat<TestReport> assertingThat,
        string expectedEndpoint)
    {
        var report = assertingThat.InstanceToAssert;
        var writeApi = Assert.IsType<ApiResults>(report.Results.Phase4WriteApi);
        Assert.True(writeApi.TotalRequests > 0, "Expected the write API test to make requests");
        Assert.Equal(0, writeApi.ErrorCount);
        Assert.False(writeApi.WasAborted);
        Assert.NotEmpty(report.WriteApiThroughputSamples);
        Assert.Equal(expectedEndpoint, report.Configuration.WriteApiEndpoint);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the whole run took at least <paramref name="minimum"/>.
    /// </summary>
    public static AssertingThat<TestReport> RanForAtLeast(
        this AssertingThat<TestReport> assertingThat,
        TimeSpan minimum)
    {
        var runtimeSeconds = assertingThat.InstanceToAssert.TotalRuntimeSeconds;
        Assert.True(runtimeSeconds >= minimum.TotalSeconds,
            $"Total runtime ({runtimeSeconds:F2}s) should be at least {minimum.TotalSeconds}s");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the summary measured the service's CPU time per event, between <paramref name="minimumMs"/> and
    /// <paramref name="maximumMs"/>.
    /// </summary>
    public static AssertingThat<TestReport> SpentCpuPerEventBetween(
        this AssertingThat<TestReport> assertingThat,
        double minimumMs,
        double maximumMs)
    {
        var msPerEvent = Assert.NotNull(assertingThat.InstanceToAssert.Summary?.Cpu.MsPerEvent);
        Assert.InRange(msPerEvent, minimumMs, maximumMs);
        return assertingThat;
    }

    private static void AssertChronological(
        string name,
        IReadOnlyList<ThroughputMetricSample> samples)
    {
        for (var i = 1; i < samples.Count; i++)
        {
            Assert.True(samples[i].ElapsedSeconds >= samples[i - 1].ElapsedSeconds,
                $"{name}[{i}].ElapsedSeconds ({samples[i].ElapsedSeconds:F3}s) should be >= {name}[{i - 1}].ElapsedSeconds ({samples[i - 1].ElapsedSeconds:F3}s)");
        }
    }

    private static void AssertDuringTheRun(string name, IEnumerable<double> elapsedSeconds, double totalRuntimeSeconds)
    {
        Assert.All(elapsedSeconds, elapsed => Assert.True(
            elapsed >= 0 && elapsed <= totalRuntimeSeconds,
            $"{name} taken at {elapsed:F3}s, outside the run (0 to {totalRuntimeSeconds:F3}s)"));
    }
}
