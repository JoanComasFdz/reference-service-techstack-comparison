using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class ComparabilityTests
{
    public sealed class Mark
    {
        [Fact]
        public void EveryRunSharesItsSettings_MarksNone()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var rust = Runs.Of("rust", runtime: 20, cpu: 10);
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust)];

            var marked = Comparability.Mark(runs);
            Assert.All(marked, run => Assert.True(run.IsComparable));
        }

        [Fact]
        public void RunsOutsideTheLargestGroup_AreMarkedWithWhatDiffers()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var rust = Runs.Of("rust", runtime: 20, cpu: 10);
            var strayRun = Runs.Of("python", runtime: 5, cpu: 1);
            var configuration = strayRun.Configuration with { ApiConcurrentWorkers = 5 };
            var ram = strayRun.System.Ram with { TotalGb = 64 };
            var system = strayRun.System with { Ram = ram, WslVersion = "WSL2" };
            var python = strayRun with { Configuration = configuration, System = system };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(python), Metrics.Measure(go), Metrics.Measure(rust)];
            string[] expected =
            [
                "API workers 5 (the others 1)",
                "memory (GB) 64 (the others 16)",
                "platform Linux 6.18 WSL2 (the others Linux 6.18)",
            ];

            var marked = Comparability.Mark(runs);
            Assert.Equal(expected, marked[0].Differences);
            Assert.True(marked[1].IsComparable);
            Assert.True(marked[2].IsComparable);
            Assert.False(marked[0].IsRanked);
        }

        [Fact]
        public void ARunUsedOtherWarmupLimits_DoesNotRankIt()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var rust = Runs.Of("rust", runtime: 20, cpu: 10);
            var skippedWarmup = Runs.Of("java", runtime: 25, cpu: 10);
            var configuration = skippedWarmup.Configuration with { WarmupEvents = 0, WarmupApiCalls = 0 };
            var java = skippedWarmup with { Configuration = configuration };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(java), Metrics.Measure(go), Metrics.Measure(rust)];
            string[] expected =
            [
                "warmup events 0 (the others 30000)",
                "warmup API calls 0 (the others 60000)",
            ];

            var marked = Comparability.Mark(runs);
            Assert.Equal(expected, marked[0].Differences);
            Assert.False(marked[0].IsRanked);
            Assert.True(marked[1].IsComparable);
            Assert.True(marked[2].IsComparable);
        }

        [Fact]
        public void ARunDidNotRecordItsWarmupLimits_DoesNotRankIt()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var rust = Runs.Of("rust", runtime: 20, cpu: 10);
            var olderRun = Runs.Of("bun", runtime: 25, cpu: 10);
            var configuration = olderRun.Configuration with { WarmupEvents = null, WarmupApiCalls = null };
            var bun = olderRun with { Configuration = configuration };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(bun), Metrics.Measure(go), Metrics.Measure(rust)];
            string[] expected =
            [
                "warmup events not recorded (the others 30000)",
                "warmup API calls not recorded (the others 60000)",
            ];

            var marked = Comparability.Mark(runs);
            Assert.Equal(expected, marked[0].Differences);
            Assert.False(marked[0].IsRanked);
        }

        [Fact]
        public void TwoGroupsAreAsLarge_TakesTheOneWithTheLatestRun()
        {
            var go = Runs.Of("go", runtime: 30, cpu: 10);
            var laterDate = go.TestDate.AddHours(1);
            var laterRun = Runs.Of("rust", runtime: 20, cpu: 10);
            var rust = laterRun with { TestDate = laterDate, TesterVersion = "1.0.0+0123456789abcdef" };
            IReadOnlyList<RunMetrics> runs = [Metrics.Measure(go), Metrics.Measure(rust)];
            string[] expected = ["tester not recorded (the others 0123456)"];

            var marked = Comparability.Mark(runs);
            Assert.Equal(expected, marked[0].Differences);
            Assert.True(marked[1].IsComparable);
        }
    }

    public sealed class ReadTesterCommit
    {
        [Theory]
        [InlineData("1.0.0+f817ba8c2da8d51556877326034c993450e2e2b4", "f817ba8")]
        [InlineData("1.0.0+abc", "abc")]
        [InlineData("1.0.0", "1.0.0")]
        [InlineData(null, "not recorded")]
        [InlineData("", "not recorded")]
        public void VersionWithACommit_IsTheShortCommitAfterThePlus(string? version, string expected)
        {
            var commit = Comparability.ReadTesterCommit(version);
            Assert.Equal(expected, commit);
        }
    }
}
