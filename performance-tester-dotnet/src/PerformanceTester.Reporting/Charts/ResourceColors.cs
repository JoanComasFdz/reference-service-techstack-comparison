using ScottPlot;

namespace PerformanceTester.Reporting.Charts;

/// <summary>
/// A resource panel's name and colours: CPU and RAM lines, and their averages.
/// </summary>
internal sealed record ResourceColors(string Name, Color Cpu, Color CpuAverage, Color Ram, Color RamAverage)
{
    /// <summary>The service's panel.</summary>
    public static ResourceColors Service { get; } = new("Service", ChartStyle.ServiceCpu, ChartStyle.ServiceCpuAvg, ChartStyle.ServiceRam, ChartStyle.ServiceRamAvg);

    /// <summary>RabbitMQ's panel.</summary>
    public static ResourceColors RabbitMq { get; } = new("RabbitMQ", ChartStyle.RabbitMqCpu, ChartStyle.RabbitMqCpuAvg, ChartStyle.RabbitMqRam, ChartStyle.RabbitMqRamAvg);

    /// <summary>PostgreSQL's panel.</summary>
    public static ResourceColors Postgres { get; } = new("PostgreSQL", ChartStyle.PostgresCpu, ChartStyle.PostgresCpuAvg, ChartStyle.PostgresRam, ChartStyle.PostgresRamAvg);

    /// <summary>The machine's panel.</summary>
    public static ResourceColors System { get; } = new("Overall System", ChartStyle.SystemCpu, ChartStyle.SystemCpuAvg, ChartStyle.SystemRam, ChartStyle.SystemRamAvg);
}
