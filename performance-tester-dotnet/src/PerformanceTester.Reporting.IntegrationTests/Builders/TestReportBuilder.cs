using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// Fluent builder for creating TestReport instances in integration tests.
/// Provides sensible defaults while allowing targeted customization.
/// </summary>
public class TestReportBuilder
{
    private string _processName = "testService";
    private int _processPort = 8099;
    private double _runtime = 100.0;
    private double _avgCpu = 25.0;
    private double _avgMemory = 150.0;
    private double _eventsThroughput = 1000.0;
    private double _eventsCv = 5.0;
    private double _apiThroughput = 100.0;
    private double _apiCv = 3.0;
    private DateTime _testDate = new DateTime(2025, 11, 13, 14, 25, 30, DateTimeKind.Utc);

    // Optional overrides for advanced customization
    private PhaseTimestamps? _phaseTimestamps;
    private TestResults? _results;
    private ReportConfiguration? _configuration;
    private SystemInfo? _systemInfo;
    private IReadOnlyList<ThroughputMetricSample>? _eventsThroughputSamples;
    private IReadOnlyList<ThroughputMetricSample>? _apiThroughputSamples;
    private IReadOnlyList<ProcessResourceSample>? _processResourceSamples;
    private IReadOnlyList<SystemResourceSample>? _systemResourceSamples;
    private IReadOnlyList<ContainerResourceSample>? _rabbitmqResourceSamples;
    private IReadOnlyList<ContainerResourceSample>? _postgresResourceSamples;

    public TestReportBuilder WithProcessName(string name)
    {
        _processName = name;
        return this;
    }

    public TestReportBuilder WithProcessPort(int port)
    {
        _processPort = port;
        return this;
    }

    public TestReportBuilder WithRuntime(double seconds)
    {
        _runtime = seconds;
        return this;
    }

    public TestReportBuilder WithCpu(double avgPercent)
    {
        _avgCpu = avgPercent;
        return this;
    }

    public TestReportBuilder WithMemory(double avgMb)
    {
        _avgMemory = avgMb;
        return this;
    }

    public TestReportBuilder WithEventsThroughput(double rate, double cv = 5.0)
    {
        _eventsThroughput = rate;
        _eventsCv = cv;
        return this;
    }

    public TestReportBuilder WithApiThroughput(double rate, double cv = 3.0)
    {
        _apiThroughput = rate;
        _apiCv = cv;
        return this;
    }

    public TestReportBuilder WithTestDate(DateTime date)
    {
        _testDate = date;
        return this;
    }

    public TestReportBuilder WithPhaseTimestamps(PhaseTimestamps timestamps)
    {
        _phaseTimestamps = timestamps;
        return this;
    }

    public TestReportBuilder WithResults(TestResults results)
    {
        _results = results;
        return this;
    }

    public TestReportBuilder WithConfiguration(ReportConfiguration configuration)
    {
        _configuration = configuration;
        return this;
    }

    public TestReportBuilder WithSystemInfo(SystemInfo systemInfo)
    {
        _systemInfo = systemInfo;
        return this;
    }

    public TestReportBuilder WithEventsThroughputSamples(IReadOnlyList<ThroughputMetricSample> samples)
    {
        _eventsThroughputSamples = samples;
        return this;
    }

    public TestReportBuilder WithApiThroughputSamples(IReadOnlyList<ThroughputMetricSample> samples)
    {
        _apiThroughputSamples = samples;
        return this;
    }

    public TestReportBuilder WithProcessResourceSamples(IReadOnlyList<ProcessResourceSample> samples)
    {
        _processResourceSamples = samples;
        return this;
    }

    public TestReportBuilder WithSystemResourceSamples(IReadOnlyList<SystemResourceSample> samples)
    {
        _systemResourceSamples = samples;
        return this;
    }

    public TestReportBuilder WithRabbitmqResourceSamples(IReadOnlyList<ContainerResourceSample> samples)
    {
        _rabbitmqResourceSamples = samples;
        return this;
    }

    public TestReportBuilder WithPostgresResourceSamples(IReadOnlyList<ContainerResourceSample> samples)
    {
        _postgresResourceSamples = samples;
        return this;
    }

    public TestReportBuilder WithAllContainerSamples(IReadOnlyList<ContainerResourceSample> samples)
    {
        _rabbitmqResourceSamples = samples;
        _postgresResourceSamples = samples;
        return this;
    }

    public TestReport Build()
    {
        // Use custom samples if provided, otherwise generate defaults
        var eventsSamples = _eventsThroughputSamples ?? ThroughputMetricSampleBuilder.Create(_testDate, _eventsThroughput, _eventsCv);
        var apiSamples = _apiThroughputSamples ?? ThroughputMetricSampleBuilder.Create(_testDate.AddSeconds(30), _apiThroughput, _apiCv);
        var processSamples = _processResourceSamples ?? ResourceSampleBuilder.CreateProcess(_testDate, _avgCpu, _avgMemory);
        var systemSamples = _systemResourceSamples ?? ResourceSampleBuilder.CreateSystem(_testDate, count: 5);
        var containerSamples = ResourceSampleBuilder.CreateContainer(_testDate, count: 5);
        var rabbitmqSamples = _rabbitmqResourceSamples ?? containerSamples;
        var postgresSamples = _postgresResourceSamples ?? containerSamples;

        var phases = _phaseTimestamps ?? new PhaseTimestamps
        {
            Phase1Start = 0.0,
            Phase1End = 5.0,
            Phase2Start = 5.0,
            Phase2End = 40.0,
            Phase3Start = 40.0,
            Phase3End = _runtime
        };
        // The service at its average CPU through every phase.
        var eventsCpuSeconds = _avgCpu / 100 * (phases.Phase2End - phases.Phase2Start);
        var apiCpuSeconds = _avgCpu / 100 * (phases.Phase3End - phases.Phase3Start);
        var report = new TestReport
        {
            TestDate = _testDate,
            TotalRuntimeSeconds = _runtime,

            PhaseTimestamps = phases,

            MonitoredProcess = new MonitoredProcess
            {
                Name = _processName,
                Pid = 12345,
                Port = _processPort
            },

            System = _systemInfo ?? SystemInfoBuilder.CreateDefault(),

            Configuration = _configuration ?? new ReportConfiguration
            {
                NumEvents = 10000,
                ApiDuration = "30s",
                ApiConcurrentWorkers = 1,
                RabbitmqExchange = "referenceservice.comparison",
                ConsumerQueue = "service-tester",
                ApiEndpoint = $"http://localhost:8099/kpi",
                PublishEventType = "instrument.status.changed",
                ConsumeEventType = "instrumentstatus.kpi.updated"
            },

            Results = _results ?? new TestResults
            {
                Phase1Publish = new PublishResults
                {
                    DurationSeconds = 5.0,
                    ThroughputEventsPerSec = 2000.0
                },
                Phase2Consume = new ConsumeResults
                {
                    DurationSeconds = 35.0,
                    ThroughputEventsPerSec = _eventsThroughput,
                    CpuSeconds = eventsCpuSeconds
                },
                Phase3Api = new ApiResults
                {
                    DurationSeconds = _runtime - 40.0,
                    TotalRequests = 3000,
                    ThroughputCallsPerSec = _apiThroughput,
                    SuccessCount = 3000,
                    SuccessPercentage = 100.0,
                    ErrorCount = 0,
                    ErrorPercentage = 0.0,
                    CpuSeconds = apiCpuSeconds
                }
            },

            EventsThroughputSamples = eventsSamples,
            ApiThroughputSamples = apiSamples,
            ProcessResourceSamples = processSamples,
            SystemResourceSamples = systemSamples,
            RabbitMqResourceSamples = rabbitmqSamples,
            PostgresResourceSamples = postgresSamples
        };
        // The summary the test stores, from the report as built.
        var summary = RunSummaries.Summarize(report);
        return report with { Summary = summary };
    }
}
