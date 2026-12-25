using PerformanceTester.Functional;
using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class FormattingTests
{
    public sealed class FormatNumber
    {
        [Fact]
        public void AnyCulture_UsesAPoint()
        {
            var text = Cultures.Under(Cultures.German, () => Formatting.FormatNumber(1234.5678, 2));
            Assert.Equal("1234.57", text);
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void NotAFiniteNumber_IsNotAvailable(double value)
        {
            var text = Formatting.FormatNumber(value, 2);
            Assert.Equal("N/A", text);
        }

        [Fact]
        public void NotMeasured_IsNotAvailable()
        {
            var unmeasured = new Option<double>.None();

            var text = Formatting.FormatNumber(unmeasured, 2);
            Assert.Equal("N/A", text);
        }
    }

    public sealed class FormatUtcDate
    {
        [Fact]
        public void AnyDate_SaysItIsUtc()
        {
            var date = new DateTime(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);

            var text = Cultures.Under(Cultures.German, () => Formatting.FormatUtcDate(date));
            Assert.Equal("2026-12-17 09:05:07 UTC", text);
        }
    }

    public sealed class FormatDate
    {
        [Fact]
        public void AnyCulture_IsTheSame()
        {
            var date = new DateTime(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);

            var text = Cultures.Under(Cultures.German, () => Formatting.FormatDate(date));
            Assert.Equal("2026-12-17 09:05:07", text);
        }
    }

    public sealed class FormatDuration
    {
        [Theory]
        [InlineData(5.9, "5s")]
        [InlineData(125, "2m 5s")]
        [InlineData(3665, "1h 1m 5s")]
        [InlineData(3605, "1h 0m 5s")]
        public void LargerUnitsThatAreZero_AreLeftOut(double seconds, string expected)
        {
            var text = Formatting.FormatDuration(seconds);
            Assert.Equal(expected, text);
        }
    }
}
