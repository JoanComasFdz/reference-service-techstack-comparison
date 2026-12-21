using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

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

    [Fact]
    public void OfSegments_ShouldWeighEachSegmentsMarginByItsShareAndLeaveOutTheStepBetweenThem()
    {
        // Two segments of 4 at levels 10 and 50, each with the margin m of [9, 11, 9, 11]: √((m / 2)² + (m / 2)²) = m / √2.
        IReadOnlyList<double> low = [9, 11, 9, 11];
        IReadOnlyList<double> high = [49, 51, 49, 51];
        IReadOnlyList<IReadOnlyList<double>> segments = [low, high];
        var expected = MeanMargin.Of(low) / Math.Sqrt(2);

        var segmented = MeanMargin.OfSegments(segments);
        Assert.Equal(expected, segmented, 9);
    }

    [Fact]
    public void OfSegments_WithOneSegment_ShouldBeItsMargin()
    {
        IReadOnlyList<double> samples = [9, 11, 9, 11];
        IReadOnlyList<IReadOnlyList<double>> segments = [samples];

        var segmented = MeanMargin.OfSegments(segments);
        var single = MeanMargin.Of(samples);
        Assert.Equal(single, segmented, 9);
    }
}
