using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.Infrastructure.Tests.Text;

public sealed class ControlCharactersTests
{
    public sealed class Clean
    {
        [Theory]
        [InlineData("my\nservice", "my service")]
        [InlineData("my\r\n\tservice", "my service")]
        [InlineData("\nservice\n", "service")]
        [InlineData("goReferenceService", "goReferenceService")]
        [InlineData("go ReferenceService.exe", "go ReferenceService.exe")]
        [InlineData("\n\r\t", "")]
        public void RunsOfControlCharacters_BecomeOneSpaceAndAreTrimmed(string text, string expected)
        {
            var cleaned = ControlCharacters.Clean(text);
            Assert.Equal(expected, cleaned);
        }
    }
}
