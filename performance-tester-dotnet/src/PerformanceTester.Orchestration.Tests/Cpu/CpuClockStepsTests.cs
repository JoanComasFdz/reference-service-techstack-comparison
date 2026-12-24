using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Cpu;

namespace PerformanceTester.Orchestration.Tests.Cpu;

public sealed class CpuClockStepsTests
{
    private static readonly TimeSpan TenMs = TimeSpan.FromMilliseconds(10);

    public sealed class FindCoarse
    {
        [Fact]
        public void TheCpuTimeSpansFewSteps_GivesTheStepsAndTheErrorTheyAllow()
        {
            // 0.5 s of CPU at a 10 ms clock is 50 steps; two steps off is 4 % of it.
            var cpuTime = TimeSpan.FromSeconds(0.5);
            var coarse = new CoarseCpuTime(50, 4);
            var expected = new Option<CoarseCpuTime>.Some(coarse);

            var found = CpuClockSteps.FindCoarse(cpuTime, TenMs);
            Assert.Equal(expected, found);
        }

        [Fact]
        public void TheCpuTimeSpansTheMinimumSteps_FindsNone()
        {
            var cpuTime = TimeSpan.FromSeconds(1);
            var expected = new Option<CoarseCpuTime>.None();

            var found = CpuClockSteps.FindCoarse(cpuTime, TenMs);
            Assert.Equal(expected, found);
        }
    }
}
