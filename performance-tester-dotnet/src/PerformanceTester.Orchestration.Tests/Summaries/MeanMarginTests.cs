using PerformanceTester.Orchestration.Summaries;

namespace PerformanceTester.Orchestration.Tests.Summaries;

public sealed class MeanMarginTests
{
    [Fact]
    public void Of_WithIndependentSamples_ShouldBeTheStudentTIntervalOfTheMean()
    {
        // Mean 10, sample standard deviation √(4 / 3) ≈ 1.155; the lag-1 autocorrelation is negative, so taken as 0:
        // 4 independent samples, t(0.975, 3) ≈ 3.182, margin ≈ 3.182 × 1.155 / 2 ≈ 1.837.
        double[] samples = [9, 11, 9, 11];

        var margin = MeanMargin.Of(samples);
        Assert.Equal(1.837, margin, 3);
    }

    [Fact]
    public void Of_WithSamplesThatMoveTogether_ShouldCountFewerIndependentOnesAndBeWider()
    {
        double[] alternating = [9, 11, 9, 11, 9, 11, 9, 11, 9, 11, 9, 11];
        double[] trending = [9, 9, 9, 11, 11, 11, 9, 9, 9, 11, 11, 11];

        var independent = MeanMargin.Of(alternating);
        var together = MeanMargin.Of(trending);
        Assert.True(together > independent * 1.5, $"{together} should be well above {independent}");
    }

    [Theory]
    [InlineData(new double[] { })]
    [InlineData(new double[] { 5, 7 })]
    [InlineData(new double[] { 5, 5, 5, 5 })]
    public void Of_WhenItCantBeEstimated_ShouldBeZero(double[] samples)
    {
        var margin = MeanMargin.Of(samples);
        Assert.Equal(0, margin);
    }
}
