using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Tests.Reading;

public sealed class ProcMeminfoTests
{
    public sealed class Parse
    {
        [Fact]
        public void MemAvailable_IsUsedWithMemTotal()
        {
            const string text = """
                MemTotal:       16384000 kB
                MemFree:         2048000 kB
                MemAvailable:    8192000 kB
                Buffers:          512000 kB
                """;
            // 16000 MB in total, 8000 MB available: 8000 MB (50 %) used.
            var expected = new MemoryUsage(16000.0, 8000.0, 50.0);

            var usage = ProcMeminfo.Parse(text).OrThrow();
            Assert.Equal(expected, usage);
        }

        [Fact]
        public void WithoutMemAvailable_FallsBackToMemFree()
        {
            const string text = "MemTotal: 4096000 kB\nMemFree: 1024000 kB\n";
            var expected = new MemoryUsage(4000.0, 3000.0, 75.0);

            var usage = ProcMeminfo.Parse(text).OrThrow();
            Assert.Equal(expected, usage);
        }

        [Theory]
        [InlineData("MemFree: 1024 kB\n")]
        [InlineData("MemTotal: 0 kB\nMemFree: 0 kB\n")]
        [InlineData("MemTotal: lots kB\n")]
        public void WithoutAPositiveMemTotal_Fails(string text)
        {
            var parsed = ProcMeminfo.Parse(text);
            var failure = Assert.IsType<Result<MemoryUsage, string>.Failure>(parsed);
            Assert.Equal("/proc/meminfo has no positive MemTotal", failure.Error);
        }
    }

    public sealed class ParseRam
    {
        [Fact]
        public void MemTotal_IsGivenInGbRoundedToTwoDecimals()
        {
            // 16054000 kB is 15.31 GiB.
            const string text = "MemTotal:       16054000 kB\nMemFree:        12000000 kB\nMemAvailable:   14000000 kB\n";
            var expected = new MachineRam { TotalGb = 15.31 };

            var ram = ProcMeminfo.ParseRam(text).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Theory]
        [InlineData("MemFree: 1024 kB\n")]
        [InlineData("MemTotal: abc kB\n")]
        public void WithoutAPositiveMemTotal_Fails(string text)
        {
            var parsed = ProcMeminfo.ParseRam(text);
            var failure = Assert.IsType<Result<MachineRam, string>.Failure>(parsed);
            Assert.Equal("/proc/meminfo has no positive MemTotal", failure.Error);
        }
    }
}
