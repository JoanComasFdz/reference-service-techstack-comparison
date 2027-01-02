using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

public sealed class K6ScriptTests
{
    private static LoadDuration ParseDuration(TimeSpan value) => LoadDuration.Parse(value).OrThrow();

    public sealed class FormatDuration
    {
        [Theory]
        [InlineData(30, "30s")]
        [InlineData(90, "90s")]
        [InlineData(120, "120s")]
        [InlineData(3600, "3600s")]
        public void WholeSeconds_WritesSeconds(int seconds, string expected)
        {
            var time = TimeSpan.FromSeconds(seconds);
            var duration = ParseDuration(time);
            var formatted = K6Script.FormatDuration(duration);
            Assert.Equal(expected, formatted);
        }

        [Fact]
        public void NotWholeSeconds_WritesMilliseconds()
        {
            var time = TimeSpan.FromMilliseconds(1500);
            var duration = ParseDuration(time);
            var formatted = K6Script.FormatDuration(duration);
            Assert.Equal("1500ms", formatted);
        }
    }

    public sealed class Render
    {
        [Fact]
        public void ReadTest_HasTheSettingsWrittenIn()
        {
            var targetUrl = TargetUrl.Parse("http://localhost:8094/kpi").OrThrow();
            var time = TimeSpan.FromSeconds(30);
            var duration = ParseDuration(time);
            var virtualUsers = VirtualUsers.Parse(4).OrThrow();
            var failureLimit = ConsecutiveFailureLimit.Parse(3).OrThrow();

            var read = ReferenceCalls.Read(targetUrl);

            var script = K6Script.Render(read, duration, virtualUsers, failureLimit);
            Assert.Contains("const url = \"http://localhost:8094/kpi\";", script);
            Assert.Contains("const method = \"GET\";", script);
            Assert.Contains("const expectedStatus = 200;", script);
            Assert.Contains("const integerField = null;", script);
            Assert.Contains("const bodyParts = null;", script);
            Assert.Contains("duration: '30s'", script);
            Assert.Contains("vus: 4,", script);
            Assert.Contains("systemTags: ['expected_response'],", script);
            Assert.Contains("http.expectedStatuses(expectedStatus)", script);
            Assert.Contains("const maxConsecutiveFailures = 3;", script);
            Assert.DoesNotContain("{{", script);
        }

        [Fact]
        public void TheUrlHasAQuote_EscapesIt()
        {
            var targetUrl = TargetUrl.Parse("http://localhost:8094/kpi?name='x'").OrThrow();
            var time = TimeSpan.FromSeconds(1);
            var duration = ParseDuration(time);
            var virtualUsers = VirtualUsers.Parse(1).OrThrow();
            var failureLimit = ConsecutiveFailureLimit.Parse(0).OrThrow();

            var read = ReferenceCalls.Read(targetUrl);

            var script = K6Script.Render(read, duration, virtualUsers, failureLimit);
            Assert.Contains("const url = \"http://localhost:8094/kpi?name=\\u0027x\\u0027\";", script);
        }

        [Fact]
        public void AWriteWithABody_WritesTheCallAndTheBodyParts()
        {
            var targetUrl = TargetUrl.Parse("http://localhost:8094/instrument-status").OrThrow();
            var time = TimeSpan.FromSeconds(30);
            var duration = ParseDuration(time);
            var virtualUsers = VirtualUsers.Parse(4).OrThrow();
            var failureLimit = ConsecutiveFailureLimit.Parse(3).OrThrow();
            var write = ReferenceCalls.Write(targetUrl);

            var script = K6Script.Render(write, duration, virtualUsers, failureLimit);
            Assert.Contains("const url = \"http://localhost:8094/instrument-status\";", script);
            Assert.Contains("const method = \"POST\";", script);
            Assert.Contains("const expectedStatus = 201;", script);
            Assert.Contains("const integerField = \"id\";", script);
            Assert.Contains("{ kind: 'id' }", script);
            Assert.Contains("{ kind: 'cycle', count: 999 }", script);
            Assert.Contains("{ kind: 'pick', values: [\"IDLE\", \"RUNNING\"] }", script);
            Assert.Contains("{ kind: 'now' }", script);
            Assert.DoesNotContain("{{", script);
        }
    }
}
