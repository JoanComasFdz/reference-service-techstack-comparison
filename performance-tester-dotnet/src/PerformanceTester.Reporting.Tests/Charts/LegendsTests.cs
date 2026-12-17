using System.Globalization;
using PerformanceTester.Reporting.Charts;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class LegendsTests
{
    [Fact]
    public void Throughput_ShouldListTheSummaryWithAPoint()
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
        const string expected = "Events\nAvg: 2543.1 (0.39ms)\nMin: 2100.5\nMax: 2890.2\nMode: 2543\nStd Dev: 125.4\nCV: 4.9%\n";
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var legend = Legends.Throughput("Events", summary);
            Assert.Equal(expected, legend);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Resource_ShouldListTheSummaryWithTheUnit()
    {
        var summary = new ResourceSummary { Avg = 25.3, Min = 18.2, Max = 42.1, Mode = 24, Unit = "%" };
        const string expected = "CPU %\nAvg: 25.3 %\nMin: 18.2 %\nMax: 42.1 %\nMode: 24 %\n";

        var legend = Legends.Resource("CPU %", summary);
        Assert.Equal(expected, legend);
    }
}
