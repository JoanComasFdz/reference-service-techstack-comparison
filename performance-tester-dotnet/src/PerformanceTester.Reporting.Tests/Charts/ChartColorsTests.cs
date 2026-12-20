using PerformanceTester.Reporting.Charts;

namespace PerformanceTester.Reporting.Tests.Charts;

public sealed class ChartColorsTests
{
    [Fact]
    public void ChartColors_ShouldMatchSpecification()
    {
        AssertHex("#2ecc71", ChartColors.EventsPrimary);
        AssertHex("#27ae60", ChartColors.EventsAverage);
        AssertHex("#e67e22", ChartColors.ApiPrimary);
        AssertHex("#d35400", ChartColors.ApiAverage);

        AssertHex("#3498db", ChartColors.ServiceCpu);
        AssertHex("#2980b9", ChartColors.ServiceCpuAvg);
        AssertHex("#e74c3c", ChartColors.ServiceRam);
        AssertHex("#c0392b", ChartColors.ServiceRamAvg);

        AssertHex("#9b59b6", ChartColors.RabbitMqCpu);
        AssertHex("#8e44ad", ChartColors.RabbitMqCpuAvg);
        AssertHex("#e67e22", ChartColors.RabbitMqRam);
        AssertHex("#d35400", ChartColors.RabbitMqRamAvg);

        AssertHex("#16a085", ChartColors.PostgresCpu);
        AssertHex("#138d75", ChartColors.PostgresCpuAvg);
        AssertHex("#f39c12", ChartColors.PostgresRam);
        AssertHex("#e67e22", ChartColors.PostgresRamAvg);

        AssertHex("#34495e", ChartColors.SystemCpu);
        AssertHex("#2c3e50", ChartColors.SystemCpuAvg);
        AssertHex("#c0392b", ChartColors.SystemRam);
        AssertHex("#a93226", ChartColors.SystemRamAvg);

        AssertHex("#27ae60", ChartColors.ConsumePhase);
        AssertHex("#2980b9", ChartColors.ConsumeBoundary);
        AssertHex("#e67e22", ChartColors.ApiPhase);
    }

    private static void AssertHex(string expectedHex, ScottPlot.Color color)
    {
        var hex = $"#{color.R:x2}{color.G:x2}{color.B:x2}";
        Assert.Equal(expectedHex, hex);
    }
}
