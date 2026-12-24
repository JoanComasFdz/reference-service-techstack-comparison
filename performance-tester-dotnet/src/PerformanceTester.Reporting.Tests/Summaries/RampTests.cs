using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class RampTests
{
    public sealed class CalculatePercent
    {
        [Fact]
        public void FewerThanTenRates_IsNaN()
        {
            IReadOnlyList<double> rates = [100, 200, 300];

            var ramp = Ramp.CalculatePercent(rates);
            Assert.True(double.IsNaN(ramp));
        }

        [Fact]
        public void EnoughRates_ComparesTheFirstTenPercentWithTheSecondHalf()
        {
            IReadOnlyList<double> rates = [200, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400];

            var ramp = Ramp.CalculatePercent(rates);
            Assert.Equal(37.5, ramp);
        }

        [Fact]
        public void ZeroRates_AreLeftOut()
        {
            IReadOnlyList<double> rates = [0, 0, 300, 400, 400, 400, 400, 400, 400, 400, 400, 400];

            var ramp = Ramp.CalculatePercent(rates);
            Assert.Equal(25, ramp);
        }

        [Fact]
        public void TheStartWasFaster_IsNegative()
        {
            IReadOnlyList<double> rates = [500, 400, 400, 400, 400, 400, 400, 400, 400, 400];

            var ramp = Ramp.CalculatePercent(rates);
            Assert.Equal(-25, ramp);
        }
    }
}
