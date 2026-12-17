namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// A report with the samples a chart draws: each series is included only when given.
/// </summary>
internal sealed class ChartReportBuilder(TestReport report)
{
    private TestReport _report = report;

    public ChartReportBuilder WithEvents(IReadOnlyList<ThroughputMetricSample> samples)
    {
        _report = _report with { EventsThroughputSamples = samples };
        return this;
    }

    public ChartReportBuilder WithApi(IReadOnlyList<ThroughputMetricSample> samples)
    {
        _report = _report with { ApiThroughputSamples = samples };
        return this;
    }

    public ChartReportBuilder WithService(IReadOnlyList<ProcessResourceSample> samples)
    {
        _report = _report with { ProcessResourceSamples = samples };
        return this;
    }

    public ChartReportBuilder WithRabbitMq(IReadOnlyList<ContainerResourceSample> samples)
    {
        _report = _report with { RabbitMqResourceSamples = samples };
        return this;
    }

    public ChartReportBuilder WithPostgres(IReadOnlyList<ContainerResourceSample> samples)
    {
        _report = _report with { PostgresResourceSamples = samples };
        return this;
    }

    public ChartReportBuilder WithSystem(IReadOnlyList<SystemResourceSample> samples)
    {
        _report = _report with { SystemResourceSamples = samples };
        return this;
    }

    public TestReport Build() => _report;
}
