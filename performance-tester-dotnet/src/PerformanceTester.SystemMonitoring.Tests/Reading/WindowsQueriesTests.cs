using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Tests.Reading;

public sealed class WindowsQueriesTests
{
    public sealed class ParseCpu
    {
        [Theory]
        [InlineData("37\r\n", 37.0)]
        [InlineData("20\r\n41\r\n", 30.5)]         // two processors: the average
        [InlineData("10\r\n\r\n11\r\n12\r\n", 11.0)]
        [InlineData("20 41", 30.5)]                // space-separated, as the sample script prints them
        public void SeveralProcessors_AveragesTheirLoads(string output, double expected)
        {
            var load = WindowsQueries.ParseCpu(output).OrThrow();
            Assert.Equal(expected, load);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Get-CimInstance : access denied\r\n")]
        public void WithoutANumber_Fails(string output)
        {
            var parsed = WindowsQueries.ParseCpu(output);
            Assert.IsType<Result<double, string>.Failure>(parsed);
        }
    }

    public sealed class ParseMemory
    {
        [Fact]
        public void TwoNumbers_ReadsTotalAndFreeKilobytes()
        {
            // 32000 MB in total, 8000 MB free: 24000 MB (75 %) used.
            var expected = new MemoryUsage(32000.0, 24000.0, 75.0);

            var usage = WindowsQueries.ParseMemory("32768000,8192000\r\n").OrThrow();
            Assert.Equal(expected, usage);
        }

        [Theory]
        [InlineData("32768000\r\n")]
        [InlineData("32768000,8192000,1\r\n")]
        [InlineData("lots,some\r\n")]
        [InlineData("0,0\r\n")]
        public void UnlessExactlyTwoNumbersWithAPositiveTotal_Fails(string output)
        {
            var parsed = WindowsQueries.ParseMemory(output);
            Assert.IsType<Result<MemoryUsage, string>.Failure>(parsed);
        }
    }

    public sealed class ParseSample
    {
        [Fact]
        public void AWellFormedSample_ReadsTheLoadsAndTheMemory()
        {
            var expectedMemory = new MemoryUsage(32000.0, 24000.0, 75.0);

            var sample = WindowsQueries.ParseSample("20 41|32768000,8192000").OrThrow();
            Assert.Equal(30.5, sample.Load);
            Assert.Equal(expectedMemory, sample.Memory);
        }

        [Theory]
        [InlineData("error|Access denied.", "The Windows host query failed: Access denied.")]
        [InlineData("32768000,8192000", "not 'loads|total,free'")]
        [InlineData("|32768000,8192000", "printed no load")]
        [InlineData("37|", "not 'total,free'")]
        public void TheQueryFailedOrALineIsMalformed_FailsWithWhy(string line, string expectedReason)
        {
            var parsed = WindowsQueries.ParseSample(line);
            var failure = Assert.IsType<Result<(double Load, MemoryUsage Memory), string>.Failure>(parsed);
            Assert.Contains(expectedReason, failure.Error, StringComparison.Ordinal);
        }
    }
}
