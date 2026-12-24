using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class MeasuredWindowTests
{
    public sealed class SelectInside
    {
        [Fact]
        public void SamplesAroundTheRun_KeepsOnlyThoseFromTheEventTestStartToTheApiTestEnd()
        {
            // The report's window runs from 5.12345 s to 41 s; the first sample is inside it, with no interval before it.
            var report = Reports.WithSamples();
            double[] elapsed = [5.12345, 6, 12, 41, 45];
            double[] expected = [5.12345, 6, 41];

            var measured = MeasuredWindow.SelectInside(report, elapsed, seconds => seconds);
            Assert.Equal(expected, measured);
        }

        [Fact]
        public void TheRunHasAWriteApiTest_EndsWithIt()
        {
            var report = Reports.WithSamples();
            var phases = report.PhaseTimestamps with { Phase4Start = 42, Phase4End = 72 };
            var withWriteTest = report with { PhaseTimestamps = phases };
            // 6's interval starts at 2, before the event test; 12's and 43's start in the pauses before the API tests.
            double[] elapsed = [2, 6, 7, 12, 41, 43, 72, 75];
            double[] expected = [7, 41, 72];

            var measured = MeasuredWindow.SelectInside(withWriteTest, elapsed, seconds => seconds);
            Assert.Equal(expected, measured);
        }

        [Fact]
        public void PausesBetweenThePhases_AreLeftOut()
        {
            // The event test ends at 10 s and the read API test starts at 11 s: 10.5 is in the pause.
            var report = Reports.WithSamples();
            double[] elapsed = [6, 10, 10.5, 12, 41];
            double[] expected = [6, 10, 41];

            var measured = MeasuredWindow.SelectInside(report, elapsed, seconds => seconds);
            Assert.Equal(expected, measured);
        }

        [Fact]
        public void SampleWhoseIntervalStartsInAPause_IsLeftOut()
        {
            // 11.5 is inside the read API test, but its interval starts at 10.5, in the pause before it.
            var report = Reports.WithSamples();
            double[] elapsed = [6, 10.5, 11.5, 12];
            double[] expected = [6, 12];

            var measured = MeasuredWindow.SelectInside(report, elapsed, seconds => seconds);
            Assert.Equal(expected, measured);
        }

        [Fact]
        public void ThePhasesTouch_KeepsTheSampleWhoseIntervalCrossesThem()
        {
            var report = Reports.WithSamples();
            var phases = report.PhaseTimestamps with { Phase3Start = 10 };
            var touching = report with { PhaseTimestamps = phases };
            double[] elapsed = [9.8, 10.3];

            var measured = MeasuredWindow.SelectInside(touching, elapsed, seconds => seconds);
            Assert.Equal(elapsed, measured);
        }

        [Fact]
        public void NoIntervalIsInside_KeepsThoseTakenInside()
        {
            // Each sample's interval starts before its phase: samples further apart than the phases are long.
            var report = Reports.WithSamples();
            double[] elapsed = [2, 6, 12, 45];
            double[] expected = [6, 12];

            var measured = MeasuredWindow.SelectInside(report, elapsed, seconds => seconds);
            Assert.Equal(expected, measured);
        }

        [Fact]
        public void NoneIsInsideTheWindow_KeepsThemAll()
        {
            var report = Reports.WithSamples();
            double[] elapsed = [1, 2, 50];

            var measured = MeasuredWindow.SelectInside(report, elapsed, seconds => seconds);
            Assert.Equal(elapsed, measured);
        }
    }
}
