using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class LegendsTests
{
    public sealed class DescribeThroughput
    {
        [Fact]
        public void AnySummary_ListsItWithAPoint()
        {
            var summary = new ThroughputSummary
            {
                AvgRate = 2543.1,
                PeakRate = 2890.2,
                MinRate = 2100.5,
                StdDevRate = 125.4,
                CvRate = 4.9,
                AvgResponseTimeMs = 0.393,
                TotalSamples = 10,
                TotalCount = 25000,
            };
            const string expected = "Events\nAvg: 2543.1 (0.39 ms each)\nMin: 2100.5\nMax: 2890.2\nStd Dev: 125.4\nCV: 4.9%\n";

            var legend = Cultures.Under(Cultures.German, () => Legends.DescribeThroughput("Events", summary));
            Assert.Equal(expected, legend);
        }
    }

    public sealed class DescribeResource
    {
        [Fact]
        public void AnySummary_ListsItWithTheUnit()
        {
            var summary = new ResourceSummary { Avg = 25.3, Min = 18.2, Max = 42.1, Mode = 24, Unit = "%" };
            const string expected = "CPU %\nAvg: 25.3 %\nMin: 18.2 %\nMax: 42.1 %\nMode: 24 %\n";

            var legend = Legends.DescribeResource("CPU %", summary);
            Assert.Equal(expected, legend);
        }
    }
}
