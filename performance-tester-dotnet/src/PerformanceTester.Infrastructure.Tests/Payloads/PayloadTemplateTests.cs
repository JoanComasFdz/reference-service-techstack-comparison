using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Testing;

namespace PerformanceTester.Infrastructure.Tests.Payloads;

public sealed class PayloadTemplateTests
{
    private static readonly DateTimeOffset Time = new(2027, 1, 2, 4, 50, 35, TimeSpan.Zero);

    public sealed class Parse
    {
        [Fact]
        public void TextWithoutPlaceholders_IsOneTextPart()
        {
            var template = PayloadTemplate.Parse("""{"a":1}""").OrThrow();

            var part = Assert.Single(template.Parts);
            var text = Assert.IsType<TemplatePart.Text>(part);
            Assert.Equal("""{"a":1}""", text.Value);
        }

        [Fact]
        public void EveryPlaceholder_IsItsOwnPartBetweenTheTexts()
        {
            IReadOnlyList<Type> expected =
            [
                typeof(TemplatePart.Text),
                typeof(TemplatePart.Id),
                typeof(TemplatePart.Text),
                typeof(TemplatePart.Sequence),
                typeof(TemplatePart.Text),
                typeof(TemplatePart.Now),
                typeof(TemplatePart.Text),
                typeof(TemplatePart.Pick),
                typeof(TemplatePart.Text),
                typeof(TemplatePart.Cycle),
                typeof(TemplatePart.Text),
            ];
            IReadOnlyList<string> picked = ["X", "Y"];

            var template = PayloadTemplate.Parse("a{{id}}b{{seq}}{{now}}{{pick:X,Y}}{{cycle:12}}").OrThrow();
            var types = template.Parts.Select(part => part.GetType()).ToList();
            Assert.Equal(expected, types);
            var pick = Assert.IsType<TemplatePart.Pick>(template.Parts[7]);
            Assert.Equal(picked, pick.Values);
            var cycle = Assert.IsType<TemplatePart.Cycle>(template.Parts[9]);
            Assert.Equal(12, cycle.Count);
        }

        [Theory]
        [InlineData("{{uuid}}", "Unknown placeholder {{uuid}}")]
        [InlineData("{{id:1}}", "Unknown placeholder {{id:1}}")]
        [InlineData("{{pick:}}", "{{pick:…}} needs at least one value")]
        [InlineData("{{cycle:0}}", "{{cycle:0}} needs a whole number of at least 1")]
        [InlineData("{{cycle:many}}", "{{cycle:many}} needs a whole number of at least 1")]
        [InlineData("{{id", "never closed")]
        public void AMistake_FailsNamingIt(string text, string expected)
        {
            var parsed = PayloadTemplate.Parse(text);

            var failure = Assert.IsType<Result<PayloadTemplate, string>.Failure>(parsed);
            Assert.Contains(expected, failure.Error, StringComparison.Ordinal);
        }

        [Fact]
        public void SeveralMistakes_FailsNamingEveryOne()
        {
            var parsed = PayloadTemplate.Parse("{{uuid}} {{cycle:0}}");

            var failure = Assert.IsType<Result<PayloadTemplate, string>.Failure>(parsed);
            Assert.Contains("{{uuid}}", failure.Error, StringComparison.Ordinal);
            Assert.Contains("{{cycle:0}}", failure.Error, StringComparison.Ordinal);
        }
    }

    public sealed class Render
    {
        [Fact]
        public void EveryPlaceholder_IsFilledFromTheValues()
        {
            var template = PayloadTemplate.Parse("""{"id":"{{id}}","n":{{seq}},"at":"{{now}}"}""").OrThrow();
            var values = new PayloadValues(7, "event-7", Time);

            var rendered = Cultures.Under(Cultures.German, () => template.Render(values));
            Assert.Equal("""{"id":"event-7","n":7,"at":"2027-01-02T04:50:35.0000000+00:00"}""", rendered);
        }

        [Theory]
        [InlineData(0, "IDLE")]
        [InlineData(1, "RUNNING")]
        [InlineData(2, "ERROR")]
        [InlineData(3, "IDLE")]
        public void Pick_TakesTheValuesInTurn(int sequence, string expected)
        {
            var template = PayloadTemplate.Parse("{{pick:IDLE,RUNNING,ERROR}}").OrThrow();
            var values = new PayloadValues(sequence, "id", Time);

            var rendered = template.Render(values);
            Assert.Equal(expected, rendered);
        }

        [Theory]
        [InlineData(0, "DEVICE-001")]
        [InlineData(41, "DEVICE-042")]
        [InlineData(998, "DEVICE-999")]
        [InlineData(999, "DEVICE-001")]
        public void Cycle_CountsFromOneInTurnZeroPadded(int sequence, string expected)
        {
            var template = PayloadTemplate.Parse("DEVICE-{{cycle:999}}").OrThrow();
            var values = new PayloadValues(sequence, "id", Time);

            var rendered = template.Render(values);
            Assert.Equal(expected, rendered);
        }
    }
}
