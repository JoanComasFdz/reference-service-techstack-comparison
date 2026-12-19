using PerformanceTester.Orchestration.Warmup;

namespace PerformanceTester.Orchestration.Tests.Warmup;

public sealed class SteadyRateTests
{
    [Fact]
    public void IsSteady_WithFewerThanTwoWindows_ShouldBeFalse()
    {
        IReadOnlyList<double> rates = [400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400];

        var steady = SteadyRate.IsSteady(rates);
        Assert.False(steady);
    }

    [Fact]
    public void IsSteady_WhenTheRateOnlyVariesWithNoise_ShouldBeTrue()
    {
        IReadOnlyList<double> rates = [480, 430, 470, 455, 500, 440, 470, 420, 490, 460, 445, 475];

        var steady = SteadyRate.IsSteady(rates);
        Assert.True(steady);
    }

    [Fact]
    public void IsSteady_WhenTheLastWindowIsAtLeastThreePercentFaster_ShouldBeFalse()
    {
        IReadOnlyList<double> rates = [300, 300, 300, 300, 300, 300, 309, 309, 309, 309, 309, 309];

        var steady = SteadyRate.IsSteady(rates);
        Assert.False(steady);
    }

    [Fact]
    public void IsSteady_ShouldCompareOnlyTheLastTwoWindows()
    {
        IReadOnlyList<double> rates = [150, 200, 250, 300, 350, 400, 410, 410, 410, 410, 410, 410, 410, 410, 410, 410, 410, 410];

        var steady = SteadyRate.IsSteady(rates);
        Assert.True(steady);
    }
}
