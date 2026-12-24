using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class RampTests
{
    [Fact]
    public void CalculatePercent_WithFewerThanTenRates_ShouldBeNaN()
    {
        IReadOnlyList<double> rates = [100, 200, 300];

        var ramp = Ramp.CalculatePercent(rates);
        Assert.True(double.IsNaN(ramp));
    }

    [Fact]
    public void CalculatePercent_ShouldCompareTheFirstTenPercentWithTheSecondHalf()
    {
        IReadOnlyList<double> rates = [200, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.CalculatePercent(rates);
        Assert.Equal(37.5, ramp);
    }

    [Fact]
    public void CalculatePercent_ShouldLeaveOutZeroRates()
    {
        IReadOnlyList<double> rates = [0, 0, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.CalculatePercent(rates);
        Assert.Equal(25, ramp);
    }

    [Fact]
    public void CalculatePercent_WhenTheStartWasFaster_ShouldBeNegative()
    {
        IReadOnlyList<double> rates = [500, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.CalculatePercent(rates);
        Assert.Equal(-25, ramp);
    }
}
