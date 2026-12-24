using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MedalsTests
{
    private static Estimate ToExactEstimate(double value) => new(value, 0);

    public sealed class PlaceHighestFirst
    {
        [Fact]
        public void WithoutMargins_GivesEachDistinctValueItsOwnPlace()
        {
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(10), ToExactEstimate(30), ToExactEstimate(30), ToExactEstimate(20), ToExactEstimate(40)];
            int[] expected = [0, 1, 1, 2, 3];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void AGapWithinTheNoise_SharesThePlace()
        {
            // 1608.45 vs 1596.10: a gap of 12.35, the noise √(37² + 41²) ≈ 55.
            var first = new Estimate(1608.45, 37);
            var second = new Estimate(1596.10, 41);
            IReadOnlyList<Estimate> estimates = [second, first];
            int[] expected = [0, 0];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void AGapBeyondTheNoise_OpensTheNextPlace()
        {
            // A gap of 60, the noise √(30² + 40²) = 50.
            var first = new Estimate(1000, 30);
            var second = new Estimate(940, 40);
            IReadOnlyList<Estimate> estimates = [first, second];
            int[] expected = [0, 1];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void ChainOfSmallGaps_ComparesEachValueWithItsPlacesFirstValue()
        {
            // 96 is within the noise of 100 and shares gold; 92 is within the noise of 96, but not of 100, so it opens silver.
            var leader = new Estimate(100, 3);
            var near = new Estimate(96, 3);
            var further = new Estimate(92, 3);
            IReadOnlyList<Estimate> estimates = [further, near, leader];
            int[] expected = [0, 0, 1];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void ValuesWithin0Point1PercentWithoutMargins_SharesThePlace()
        {
            // 10000 and 9995 differ by 0.05 % of the larger; 9980 by 0.2 %.
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(9980), ToExactEstimate(9995), ToExactEstimate(10000)];
            int[] expected = [0, 0, 1];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void MissingValues_AreLeftOut()
        {
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(double.NaN), ToExactEstimate(3)];

            var podium = Medals.PlaceHighestFirst(estimates);
            var placing = Assert.Single(podium.Placings);
            Assert.Equal(3, placing.Estimate.Value);
        }

        [Fact]
        public void TheLeadersMarginIsUnknown_SharesItsPlaceHoweverLargeTheGap()
        {
            // 1000 events/s from a 2-window event test, its noise unknown: 600 can't be told apart from it.
            var leader = new Estimate(1000, double.NaN);
            var far = new Estimate(600, 5);
            IReadOnlyList<Estimate> estimates = [far, leader];
            int[] expected = [0, 0];

            var podium = Medals.PlaceHighestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }
    }

    public sealed class PlaceLowestFirst
    {
        [Fact]
        public void TwoDistinctValues_HasTwoPlaces()
        {
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(5), ToExactEstimate(1), ToExactEstimate(5)];
            double[] expectedValues = [1, 5, 5];
            int[] expectedPlaces = [0, 1, 1];

            var podium = Medals.PlaceLowestFirst(estimates);
            var values = podium.Placings.Select(placing => placing.Estimate.Value);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expectedValues, values);
            Assert.Equal(expectedPlaces, places);
        }

        [Fact]
        public void TinyValuesWithoutMargins_GivesEachItsOwnPlace()
        {
            // CPU ms per call: 0.0108 is 7 % above 0.0101, so it takes silver, not a second gold.
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(0.0200), ToExactEstimate(0.0150), ToExactEstimate(0.0108), ToExactEstimate(0.0101)];
            int[] expected = [0, 1, 2, 3];

            var podium = Medals.PlaceLowestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }

        [Fact]
        public void AFollowersMarginIsUnknown_SharesThePlaceButDoesNotWidenItForTheNext()
        {
            // 2 has an unknown margin, so it shares 1's place; 3 is compared with 1, the place's first value, and its gap
            // of 2 is beyond their noise, √(0.5² + 0.5²) ≈ 0.71, so it opens the next place.
            var first = new Estimate(1, 0.5);
            var unknown = new Estimate(2, double.NaN);
            var third = new Estimate(3, 0.5);
            IReadOnlyList<Estimate> estimates = [third, unknown, first];
            int[] expected = [0, 0, 1];

            var podium = Medals.PlaceLowestFirst(estimates);
            var places = podium.Placings.Select(placing => placing.Place);
            Assert.Equal(expected, places);
        }
    }

    public sealed class Award
    {
        [Theory]
        [InlineData(40, "40 🥇")]
        [InlineData(30, "30 🥈")]
        [InlineData(20, "20 🥉")]
        [InlineData(10, "10")]
        public void ValueOnThePodium_GetsTheMedalOfItsPlace(double value, string expected)
        {
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(40), ToExactEstimate(30), ToExactEstimate(20), ToExactEstimate(10)];
            var podium = Medals.PlaceHighestFirst(estimates);
            var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var estimate = ToExactEstimate(value);

            var awarded = Medals.Award(text, estimate, podium);
            Assert.Equal(expected, awarded);
        }

        [Fact]
        public void AValueNotOnThePodium_LeavesTheTextUnchanged()
        {
            IReadOnlyList<Estimate> estimates = [ToExactEstimate(40)];
            var podium = Medals.PlaceHighestFirst(estimates);
            var estimate = ToExactEstimate(39.9);

            var awarded = Medals.Award("39.9", estimate, podium);
            Assert.Equal("39.9", awarded);
        }
    }
}
