using PerformanceTester.Functional;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class CoverageTests
{
    private static readonly Option<string> NoStop = new Option<string>.None();

    public sealed class Calculate
    {
        [Fact]
        public void TheSamplesSpanTheWindow_CountsThoseInsideAndGivesTheLongestStretchWithoutOne()
        {
            // The report's window runs from 5.12345 s to 41 s; the samples outside it don't count.
            var report = Reports.WithSamples();
            double[] elapsed = [2, 5.5, 6, 20, 21, 40.5, 45];

            var coverage = Coverage.Calculate(report, elapsed, NoStop);
            Assert.Equal(5, coverage.Samples);
            Assert.Equal(19.5, coverage.LargestGapSeconds);
            Assert.Null(coverage.StopReason);
        }

        [Fact]
        public void TheSamplesEndEarly_CountsTheRestOfTheWindowAsAGap()
        {
            var report = Reports.WithSamples();
            double[] elapsed = [5.5, 6, 6.5, 7];

            var coverage = Coverage.Calculate(report, elapsed, NoStop);
            Assert.Equal(34, coverage.LargestGapSeconds);
        }

        [Fact]
        public void NoSampleIsInsideTheWindow_GivesTheWholeWindowAsTheGap()
        {
            var report = Reports.WithSamples();
            double[] elapsed = [2, 45];

            var coverage = Coverage.Calculate(report, elapsed, NoStop);
            Assert.Equal(0, coverage.Samples);
            Assert.Equal(35.88, coverage.LargestGapSeconds);
        }

        [Fact]
        public void TheMonitorStoppedOnItsOwn_KeepsWhy()
        {
            var report = Reports.WithSamples();
            double[] elapsed = [6, 7];
            var stop = new Option<string>.Some("the process exited");

            var coverage = Coverage.Calculate(report, elapsed, stop);
            Assert.Equal("the process exited", coverage.StopReason);
        }
    }
}
