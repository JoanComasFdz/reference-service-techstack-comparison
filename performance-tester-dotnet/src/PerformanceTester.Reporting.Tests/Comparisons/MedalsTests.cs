using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MedalsTests
{
    [Fact]
    public void HighestFirst_ShouldKeepTheThreeBestDistinctValues()
    {
        double[] values = [10, 30, 30, 20, 40];
        double[] expected = [40, 30, 20];

        var podium = Medals.HighestFirst(values);
        Assert.Equal(expected, podium.Places);
    }

    [Fact]
    public void LowestFirst_WithTwoDistinctValues_ShouldHaveTwoPlaces()
    {
        double[] values = [5, 1, 5];
        double[] expected = [1, 5];

        var podium = Medals.LowestFirst(values);
        Assert.Equal(expected, podium.Places);
    }

    [Theory]
    [InlineData(40, "40 🥇")]
    [InlineData(30, "30 🥈")]
    [InlineData(20, "20 🥉")]
    [InlineData(10, "10")]
    [InlineData(39.9995, "39.9995 🥇")]
    public void Award_ShouldAddTheMedalOfThePlaceTheValueIsOn(double value, string expected)
    {
        double[] places = [40, 30, 20];
        var podium = new Podium(places);
        var text = value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var awarded = Medals.Award(text, value, podium);
        Assert.Equal(expected, awarded);
    }
}
