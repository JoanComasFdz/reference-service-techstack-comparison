using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// A resource panel's name and colours: CPU and RAM lines, and their averages.
/// </summary>
internal sealed record ResourceColors(string Name, Color Cpu, Color CpuAverage, Color Ram, Color RamAverage)
{
    /// <summary>The service's panel.</summary>
    public static ResourceColors Service { get; } = new("Service", ChartColors.ServiceCpu, ChartColors.ServiceCpuAvg, ChartColors.ServiceRam, ChartColors.ServiceRamAvg);

    /// <summary>RabbitMQ's panel.</summary>
    public static ResourceColors RabbitMq { get; } = new("RabbitMQ", ChartColors.RabbitMqCpu, ChartColors.RabbitMqCpuAvg, ChartColors.RabbitMqRam, ChartColors.RabbitMqRamAvg);

    /// <summary>PostgreSQL's panel.</summary>
    public static ResourceColors Postgres { get; } = new("PostgreSQL", ChartColors.PostgresCpu, ChartColors.PostgresCpuAvg, ChartColors.PostgresRam, ChartColors.PostgresRamAvg);

    /// <summary>The machine's panel.</summary>
    public static ResourceColors System { get; } = new("Overall System", ChartColors.SystemCpu, ChartColors.SystemCpuAvg, ChartColors.SystemRam, ChartColors.SystemRamAvg);
}
