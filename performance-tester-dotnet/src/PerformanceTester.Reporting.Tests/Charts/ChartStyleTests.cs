using PerformanceTester.Reporting.Charts;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class ChartStyleTests
{
    [Fact]
    public void EveryColor_MatchesTheSpecification()
    {
        AssertHex("#2ecc71", ChartStyle.EventsPrimary);
        AssertHex("#27ae60", ChartStyle.EventsAverage);
        AssertHex("#e67e22", ChartStyle.ApiPrimary);
        AssertHex("#d35400", ChartStyle.ApiAverage);

        AssertHex("#3498db", ChartStyle.ServiceCpu);
        AssertHex("#2980b9", ChartStyle.ServiceCpuAvg);
        AssertHex("#e74c3c", ChartStyle.ServiceRam);
        AssertHex("#c0392b", ChartStyle.ServiceRamAvg);

        AssertHex("#9b59b6", ChartStyle.RabbitMqCpu);
        AssertHex("#8e44ad", ChartStyle.RabbitMqCpuAvg);
        AssertHex("#e67e22", ChartStyle.RabbitMqRam);
        AssertHex("#d35400", ChartStyle.RabbitMqRamAvg);

        AssertHex("#16a085", ChartStyle.PostgresCpu);
        AssertHex("#138d75", ChartStyle.PostgresCpuAvg);
        AssertHex("#f39c12", ChartStyle.PostgresRam);
        AssertHex("#e67e22", ChartStyle.PostgresRamAvg);

        AssertHex("#34495e", ChartStyle.SystemCpu);
        AssertHex("#2c3e50", ChartStyle.SystemCpuAvg);
        AssertHex("#c0392b", ChartStyle.SystemRam);
        AssertHex("#a93226", ChartStyle.SystemRamAvg);

        AssertHex("#27ae60", ChartStyle.ConsumePhase);
        AssertHex("#2980b9", ChartStyle.ConsumeBoundary);
        AssertHex("#e67e22", ChartStyle.ApiPhase);
    }

    private static void AssertHex(string expectedHex, ScottPlot.Color color)
    {
        var hex = $"#{color.R:x2}{color.G:x2}{color.B:x2}";
        Assert.Equal(expectedHex, hex);
    }
}
