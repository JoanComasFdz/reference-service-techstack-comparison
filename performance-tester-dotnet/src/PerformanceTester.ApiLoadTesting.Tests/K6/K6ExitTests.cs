using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Tests.K6;

public sealed class K6ExitTests
{
    public sealed class Interpret
    {
        private const string AbortedOutput = """
            time="2026-12-17T19:25:27Z" level=warning msg="Request Failed" error="connection refused"
            time="2026-12-17T19:25:29Z" level=error msg="test aborted: Aborting: 3 consecutive failures detected at default (file:///k6-script.js:25:15(41))"
            """;

        [Fact]
        public void Zero_IsCompleted()
        {
            var expected = new ApiLoadTestOutcome.Completed();

            var outcome = K6Exit.Interpret(0, "");
            var success = Assert.IsType<Result<ApiLoadTestOutcome, string>.Success>(outcome);
            Assert.Equal(expected, success.Value);
        }

        [Fact]
        public void Aborted_IsAbortedWithTheReason()
        {
            var expected = new ApiLoadTestOutcome.Aborted("Aborting: 3 consecutive failures detected");

            var outcome = K6Exit.Interpret(K6Exit.AbortedExitCode, AbortedOutput);
            var success = Assert.IsType<Result<ApiLoadTestOutcome, string>.Success>(outcome);
            Assert.Equal(expected, success.Value);
        }

        [Fact]
        public void AnotherCode_FailsWithTheCodeAndTheErrorOutput()
        {
            var outcome = K6Exit.Interpret(107, "level=error msg=\"SyntaxError: Unexpected token\"\n");
            var failure = Assert.IsType<Result<ApiLoadTestOutcome, string>.Failure>(outcome);
            Assert.Contains("k6 exited with code 107", failure.Error);
            Assert.Contains("SyntaxError: Unexpected token", failure.Error);
        }

        [Fact]
        public void AnotherCode_ShowsOnlyTheLastTwentyLines()
        {
            var lines = Enumerable.Range(1, 30).Select(number => $"line {number}");
            var errorOutput = string.Join("\n", lines);

            var outcome = K6Exit.Interpret(1, errorOutput);
            var failure = Assert.IsType<Result<ApiLoadTestOutcome, string>.Failure>(outcome);
            Assert.DoesNotContain("line 10\n", failure.Error + "\n");
            Assert.Contains("line 11", failure.Error);
            Assert.Contains("line 30", failure.Error);
        }
    }

    public sealed class AbortReason
    {
        [Fact]
        public void NoScriptLocation_KeepsTheWholeMessage()
        {
            var reason = K6Exit.AbortReason("level=error msg=\"test aborted: the service is down\"\nnext line");
            Assert.Equal("the service is down", reason);
        }

        [Fact]
        public void OnlyTheScriptsMessage_UsesIt()
        {
            var reason = K6Exit.AbortReason("Aborting: 5 consecutive failures detected\nsomething else");
            Assert.Equal("Aborting: 5 consecutive failures detected", reason);
        }

        [Fact]
        public void NoMessage_SaysSo()
        {
            var reason = K6Exit.AbortReason("level=warning msg=\"Request Failed\"");
            Assert.Equal("Test aborted (reason not found in output)", reason);
        }
    }
}
