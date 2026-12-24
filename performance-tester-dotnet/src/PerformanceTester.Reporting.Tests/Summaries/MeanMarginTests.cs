using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class MeanMarginTests
{
    public sealed class Calculate
    {
        [Fact]
        public void IndependentSamples_IsTheStudentTIntervalOfTheMean()
        {
            // Mean 10, sample standard deviation √(4 / 3) ≈ 1.155; the lag-1 autocorrelation is negative, so taken as 0:
            // 4 independent samples, t(0.975, 3) ≈ 3.182, margin ≈ 3.182 × 1.155 / 2 ≈ 1.837.
            double[] samples = [9, 11, 9, 11];

            var margin = MeanMargin.Calculate(samples);
            var known = Assert.NotNull(margin);
            Assert.Equal(1.837, known, 3);
        }

        [Fact]
        public void SamplesThatMoveTogether_CountsFewerIndependentOnesAndIsWider()
        {
            double[] alternating = [9, 11, 9, 11, 9, 11, 9, 11, 9, 11, 9, 11];
            double[] trending = [9, 9, 9, 11, 11, 11, 9, 9, 9, 11, 11, 11];

            var independent = MeanMargin.Calculate(alternating);
            var together = MeanMargin.Calculate(trending);
            var knownIndependent = Assert.NotNull(independent);
            var knownTogether = Assert.NotNull(together);
            Assert.True(knownTogether > knownIndependent * 1.5, $"{knownTogether} should be well above {knownIndependent}");
        }

        [Theory]
        [InlineData(new double[] { })]
        [InlineData(new double[] { 5, 7 })]
        public void TooFewSamples_IsUnknownNotZero(double[] samples)
        {
            var margin = MeanMargin.Calculate(samples);
            Assert.Null(margin);
        }

        [Fact]
        public void SamplesThatNeverVary_IsZero()
        {
            double[] samples = [5, 5, 5, 5];

            var margin = MeanMargin.Calculate(samples);
            Assert.Equal(0, margin);
        }

        [Fact]
        public void ARunStillRampingUp_IsUnknownNotZero()
        {
            // 30 samples rising from 800 to 1,000 events/s move together so much (lag-1 autocorrelation about 0.9) that
            // they count as fewer than 2 independent ones: the noise can't be estimated, which is not "no noise".
            var ramping = Enumerable.Range(0, 30).Select(index => 800 + (200.0 * index / 29)).ToList();

            var margin = MeanMargin.Calculate(ramping);
            Assert.Null(margin);
        }

        [Fact]
        public void ASteadyRunOfTheSameMean_IsKnown()
        {
            // The same mean as the ramp above, 900, with samples that vary around it instead of rising.
            var steady = Enumerable.Range(0, 30).Select(index => index % 2 == 0 ? 880.0 : 920.0).ToList();

            var margin = MeanMargin.Calculate(steady);
            var known = Assert.NotNull(margin);
            Assert.True(known > 0);
        }
    }
}
