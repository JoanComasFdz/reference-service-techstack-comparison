using PerformanceTester.Functional;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Testing;

namespace PerformanceTester.Orchestration.Tests.ValueObjects;

public sealed class DurationTextTests
{
    public sealed class Format
    {
        [Theory]
        [InlineData(7200, "2h")]
        [InlineData(3600, "1h")]
        [InlineData(5400, "90m")]
        [InlineData(120, "2m")]
        [InlineData(90, "90s")]
        [InlineData(30, "30s")]
        [InlineData(0, "0s")]
        [InlineData(1.5, "1.5s")]
        public void AnyDuration_IsWrittenAsTheUserTypesIt(double seconds, string expected)
        {
            var duration = TimeSpan.FromSeconds(seconds);

            var formatted = Cultures.Under(Cultures.German, () => DurationText.Format(duration));
            Assert.Equal(expected, formatted);
        }
    }

    public sealed class Parse
    {
        [Theory]
        [InlineData(30)]
        [InlineData(90)]
        [InlineData(120)]
        [InlineData(5400)]
        [InlineData(7200)]
        public void FormattedText_GivesTheDurationBack(int seconds)
        {
            var duration = TimeSpan.FromSeconds(seconds);

            var formatted = DurationText.Format(duration);

            var parsed = DurationText.Parse(formatted, "duration").OrThrow();
            Assert.Equal(duration, parsed);
        }
    }
}
