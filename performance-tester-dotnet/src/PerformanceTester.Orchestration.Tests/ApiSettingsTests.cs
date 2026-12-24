using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Tests;

public sealed class ApiSettingsTests
{
    private static IReadOnlyList<string> ReadErrors(Result<ApiSettings, IReadOnlyList<string>> settings) =>
        settings.Match(success => throw new InvalidOperationException("Expected a failure"), failure => failure.Error);

    public sealed class Parse
    {
        [Fact]
        public void EveryValueIsValid_KeepsThem()
        {
            var settings = ApiSettings.Parse("90s", 4, 3).OrThrow();
            Assert.Equal(TimeSpan.FromSeconds(90), settings.Duration);
            Assert.Equal(4, settings.Workers);
            Assert.Equal(3, settings.MaxConsecutiveFailures);
        }

        [Fact]
        public void TheDurationIsZero_FailsAsTooShort()
        {
            IReadOnlyList<string> expected = ["Invalid API duration: '0s' is too short"];

            var settings = ApiSettings.Parse("0s", 1, 3);
            var errors = ReadErrors(settings);
            Assert.Equal(expected, errors);
        }

        [Fact]
        public void EveryValueIsInvalid_FailsWithEveryReasonInOrder()
        {
            IReadOnlyList<string> expected =
            [
                "Invalid API duration format: 'banana'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)",
                "Virtual users must be between 1 and 1000 (got: 0)",
                "Consecutive failure limit cannot be negative (got: -1)",
            ];

            var settings = ApiSettings.Parse("banana", 0, -1);
            var errors = ReadErrors(settings);
            Assert.Equal(expected, errors);
        }
    }
}
