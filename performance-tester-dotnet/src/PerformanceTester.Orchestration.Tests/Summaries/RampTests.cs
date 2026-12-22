using PerformanceTester.Orchestration.Summaries;

namespace PerformanceTester.Orchestration.Tests.Summaries;

public sealed class RampTests
{
    [Fact]
    public void Percent_WithFewerThanTenRates_ShouldBeNaN()
    {
        IReadOnlyList<double> rates = [100, 200, 300];

        var ramp = Ramp.Percent(rates);
        Assert.True(double.IsNaN(ramp));
    }

    [Fact]
    public void Percent_ShouldCompareTheFirstTenPercentWithTheSecondHalf()
    {
        IReadOnlyList<double> rates = [200, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.Percent(rates);
        Assert.Equal(37.5, ramp);
    }

    [Fact]
    public void Percent_ShouldLeaveOutZeroRates()
    {
        IReadOnlyList<double> rates = [0, 0, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.Percent(rates);
        Assert.Equal(25, ramp);
    }

    [Fact]
    public void Percent_WhenTheStartWasFaster_ShouldBeNegative()
    {
        IReadOnlyList<double> rates = [500, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var ramp = Ramp.Percent(rates);
        Assert.Equal(-25, ramp);
    }
}
