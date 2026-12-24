using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class RunSummariesTests
{
    public sealed class Summarize
    {
        [Fact]
        public void ServiceCpuTime_IsDividedByItsWork()
        {
            // 0.5 s of CPU in the 4.87655 s event test (100 events) and 6 s in the 30 s API test (2,999 successful calls).
            // The samples (12.5 % and 20 %) would estimate the event test at 0.79 s: the CPU time is what counts.
            var measured = Reports.WithSamples();
            var report = Reports.WithCpuTime(measured, eventsCpuSeconds: 0.5, apiCpuSeconds: 6);

            var summary = RunSummaries.Summarize(report);
            Assert.Equal(5, summary.Cpu.MsPerEvent);
            Assert.Equal(2.0007, summary.Cpu.MsPerCall); // 6,000 ms / 2,999, rounded to 4 decimals
            Assert.Equal(10.25, summary.Cpu.EventsPercent); // 0.5 s / 4.87655 s, rounded to 2 decimals
            Assert.Equal(20, summary.Cpu.ApiPercent);
        }

        [Fact]
        public void WithoutCpuTime_LeavesTheCpuPerUnitOfWorkUnmeasured()
        {
            var report = Reports.WithSamples();

            var summary = RunSummaries.Summarize(report);
            Assert.Null(summary.Cpu.MsPerEvent);
            Assert.Null(summary.Cpu.MsPerCall);
            Assert.Null(summary.Cpu.EventsPercent);
            Assert.Null(summary.Cpu.MsPerEventMargin);
        }

        [Fact]
        public void CpuPerEvent_GetsTheRelativeMarginOfThePhasesCpuSamples()
        {
            // Samples at 10 % and 30 % in turn: their mean, 20 %, is ±x % of itself; 5 ms an event gets the same share.
            var measured = Reports.WithSamples();
            var sampled = Reports.WithServiceCpu(measured, 10, 30, 10, 30, 10, 30, 10, 30);
            var report = Reports.WithCpuTime(sampled, eventsCpuSeconds: 0.5, apiCpuSeconds: 6);
            double[] eventsSamples = [10, 30, 10, 30, 10, 30, 10, 30];
            var eventsMargin = MeanMargin.Calculate(eventsSamples);
            var share = Assert.NotNull(eventsMargin) / 20;

            var summary = RunSummaries.Summarize(report);
            Assert.True(share > 0);
            var expected = Math.Round(share * 5, 4);
            Assert.Equal(expected, summary.Cpu.MsPerEventMargin);
            Assert.Null(summary.Cpu.MsPerCallMargin); // no sample in the API test: unknown, not 0
        }

        [Fact]
        public void WriteTestCpuTime_IsDividedByItsSuccessfulCalls()
        {
            // 9 s of CPU in the 30 s write test (42 s to 72 s), 3,000 successful calls: 3 ms a write, 30 % of a core.
            var measured = Reports.WithSamples();
            var report = Reports.WithWriteTest(measured, successfulCalls: 3000, cpuSeconds: 9);

            var summary = RunSummaries.Summarize(report);
            Assert.Equal(3, summary.Cpu.MsPerWrite);
            Assert.Equal(30, summary.Cpu.WriteApiPercent);
            Assert.Null(summary.Cpu.MsPerWriteMargin); // no sample in the write test: unknown, not 0
        }

        [Fact]
        public void WithoutAWriteTest_LeavesTheWriteCpuUnmeasured()
        {
            var measured = Reports.WithSamples();
            var report = Reports.WithCpuTime(measured, eventsCpuSeconds: 0.5, apiCpuSeconds: 6);

            var summary = RunSummaries.Summarize(report);
            Assert.Null(summary.Cpu.MsPerWrite);
            Assert.Null(summary.Cpu.WriteApiPercent);
            Assert.Null(summary.Cpu.MsPerWriteMargin);
        }

        [Fact]
        public void CpuMargin_GetsTwoStepsOfTheCpuClockOverTheWork()
        {
            // As above, with the CPU time counted in 10 ms steps: the event test's CPU time can be off by 20 ms, which over
            // 100 events is 0.2 ms an event, added to the margin from the samples.
            var measured = Reports.WithSamples();
            var sampled = Reports.WithServiceCpu(measured, 10, 30, 10, 30, 10, 30, 10, 30);
            var stepped = Reports.WithCpuClockStep(sampled, stepMs: 10);
            var report = Reports.WithCpuTime(stepped, eventsCpuSeconds: 0.5, apiCpuSeconds: 6);
            double[] eventsSamples = [10, 30, 10, 30, 10, 30, 10, 30];
            var eventsMargin = MeanMargin.Calculate(eventsSamples);
            var share = Assert.NotNull(eventsMargin) / 20;

            var summary = RunSummaries.Summarize(report);
            var expected = Math.Round((share * 5) + 0.2, 4);
            Assert.Equal(expected, summary.Cpu.MsPerEventMargin);
        }

        [Fact]
        public void TheCpuSamplesGiveNoMargin_KeepsTheCpuMarginUnknownWhateverTheClockStep()
        {
            // The step bounds only the clock: without the noise, the margin is still unknown, not just the step.
            var measured = Reports.WithSamples();
            var stepped = Reports.WithCpuClockStep(measured, stepMs: 10);
            var report = Reports.WithCpuTime(stepped, eventsCpuSeconds: 0.5, apiCpuSeconds: 6);

            var summary = RunSummaries.Summarize(report);
            Assert.Null(summary.Cpu.MsPerCallMargin);
        }

        [Fact]
        public void Resources_AreSummarisedOverTheMeasuredWindow()
        {
            var report = Reports.WithSamples();

            var summary = RunSummaries.Summarize(report);
            var serviceCpu = Assert.IsType<Reporting.ResourceSummary>(summary.Service.Cpu);
            var serviceMemory = Assert.IsType<Reporting.ResourceSummary>(summary.Service.Memory);
            var systemCpu = Assert.IsType<Reporting.ResourceSummary>(summary.System.Cpu);
            var systemMemory = Assert.IsType<Reporting.ResourceSummary>(summary.System.Memory);
            Assert.Equal(16.25, serviceCpu.Avg);
            Assert.Equal(20, serviceCpu.Max);
            Assert.Equal(41, serviceMemory.Max);
            Assert.Equal(35, systemCpu.Avg);
            Assert.Equal(8050, systemMemory.Avg);
        }

        [Fact]
        public void WithoutSamples_LeavesTheResourcesUnmeasured()
        {
            var report = Reports.WithSamples() with { ProcessResourceSamples = [], SystemResourceSamples = [] };

            var summary = RunSummaries.Summarize(report);
            Assert.Null(summary.Service.Cpu);
            Assert.Null(summary.Service.Memory);
            Assert.Null(summary.System.Cpu);
            Assert.Null(summary.RabbitMq.Cpu);
            Assert.Null(summary.Postgres.Memory);
        }

        [Fact]
        public void Throughput_KeepsWhatTheTestMeasuredAndDescribesItsSamples()
        {
            var report = Reports.WithSamples();

            var summary = RunSummaries.Summarize(report);
            Assert.Equal(50, summary.Events.AvgRate); // the stored average, not the samples' 25
            Assert.Equal(50, summary.Events.PeakRate);
            Assert.Equal(100, summary.Api.AvgRate);
            Assert.Equal(120, summary.Api.PeakRate);
            Assert.Equal(0, summary.WriteApi.AvgRate);
        }

        [Fact]
        public void EachThroughput_StoresItsMarginAndRamp()
        {
            var measured = Reports.WithSamples();
            var report = Reports.WithEventRates(measured, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400);

            var summary = RunSummaries.Summarize(report);
            Assert.Equal(25, summary.Events.RampPercent);
            Assert.True(summary.Events.Margin > 0);
            Assert.Null(summary.Api.RampPercent); // two samples: too few
            Assert.Null(summary.Api.Margin); // too few to estimate: unknown, not 0
        }

        [Fact]
        public void SuccessfulRequests_GetTheRelativeMarginOfTheirRate()
        {
            var measured = Reports.WithSamples();
            double[] rates = [95, 105, 95, 105, 95, 105];
            IReadOnlyList<Reporting.ThroughputMetricSample> samples =
            [
                .. rates.Select((rate, index) => new Reporting.ThroughputMetricSample
                {
                    Timestamp = measured.TestDate.AddSeconds(index),
                    ElapsedSeconds = 11 + index,
                    Rate = rate,
                    CumulativeCount = (int)rate * (index + 1),
                }),
            ];
            var report = measured with { ApiThroughputSamples = samples };
            var margin = MeanMargin.Calculate(rates);
            var known = Assert.NotNull(margin);
            var storedMargin = Math.Round(known, 2);
            var expected = Math.Round(storedMargin / 100 * 2999, 2);

            var summary = RunSummaries.Summarize(report);
            Assert.Equal(storedMargin, summary.Api.Margin);
            Assert.Equal(expected, summary.SuccessfulRequestsMargin);
        }
    }
}
