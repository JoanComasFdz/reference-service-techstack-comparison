using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Tests.Reading;

public sealed class ProcStatTests
{
    public sealed class Parse
    {
        [Fact]
        public void TheAggregateCpuLine_IsSummedWithIowaitAsIdle()
        {
            const string text = """
                cpu  100 10 50 800 40 5 3 2 0 0
                cpu0 50 5 25 400 20 2 1 1 0 0
                intr 12345
                """;
            // user+nice+system+idle+iowait+irq+softirq+steal = 1010; idle+iowait = 840. guest and guest_nice are left out.
            var expected = new CpuCounters(1010, 840);

            var counters = ProcStat.Parse(text).OrThrow();
            Assert.Equal(expected, counters);
        }

        [Fact]
        public void AnOldKernelWithOnlyFourValues_StillWorks()
        {
            var expected = new CpuCounters(1000, 800);

            var counters = ProcStat.Parse("cpu 100 50 50 800\n").OrThrow();
            Assert.Equal(expected, counters);
        }

        [Theory]
        [InlineData("intr 123\nctxt 456\n", "/proc/stat has no 'cpu' line")]
        [InlineData("cpu 100 50 50\n", "/proc/stat has an unexpected 'cpu' line: cpu 100 50 50")]
        [InlineData("cpu 100 x 50 800\n", "/proc/stat has an unexpected 'cpu' line: cpu 100 x 50 800")]
        public void TheCpuLineIsMissingOrMalformed_FailsSayingWhy(string text, string expectedError)
        {
            var parsed = ProcStat.Parse(text);
            var failure = Assert.IsType<Result<CpuCounters, string>.Failure>(parsed);
            Assert.Equal(expectedError, failure.Error);
        }
    }
}
