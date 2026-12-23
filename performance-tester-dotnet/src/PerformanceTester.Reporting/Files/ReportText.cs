using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Cleans the text of a report read back from its files. The tester writes it on one line, but a file someone edited
/// could hold a line break, which would break the lines the comparison writes.
/// </summary>
internal static class ReportText
{
    /// <summary>
    /// <paramref name="report"/> with each run of control characters in its text (the service's name, the machine,
    /// the configuration, the containers) replaced by a space, and trimmed (<see cref="ControlCharacters.Clean"/>).
    /// </summary>
    public static TestReport Clean(TestReport report)
    {
        var process = report.MonitoredProcess with { Name = ControlCharacters.Clean(report.MonitoredProcess.Name) };
        var system = Machine(report.System);
        var configuration = Configuration(report.Configuration);
        var rabbitMq = Container(report.RabbitMqContainerInfo);
        var postgres = Container(report.PostgresContainerInfo);
        return report with
        {
            MonitoredProcess = process,
            System = system,
            Configuration = configuration,
            RabbitMqContainerInfo = rabbitMq,
            PostgresContainerInfo = postgres,
        };
    }

    private static SystemInfo Machine(SystemInfo system)
    {
        var cpu = system.Cpu with { Model = ControlCharacters.Clean(system.Cpu.Model) };
        var ram = system.Ram with
        {
            Speed = Optional(system.Ram.Speed),
            Type = Optional(system.Ram.Type),
            Manufacturer = Optional(system.Ram.Manufacturer),
        };
        IReadOnlyList<DiskInfo> disks = [.. system.Disks.Select(Disk)];
        return system with
        {
            Os = ControlCharacters.Clean(system.Os),
            OsRelease = ControlCharacters.Clean(system.OsRelease),
            OsVersion = ControlCharacters.Clean(system.OsVersion),
            WslVersion = Optional(system.WslVersion),
            Cpu = cpu,
            Ram = ram,
            Disks = disks,
        };
    }

    private static DiskInfo Disk(DiskInfo disk) => disk with
    {
        Name = ControlCharacters.Clean(disk.Name),
        Size = ControlCharacters.Clean(disk.Size),
        Type = ControlCharacters.Clean(disk.Type),
        Model = Optional(disk.Model),
    };

    private static ReportConfiguration Configuration(ReportConfiguration configuration) => configuration with
    {
        ApiDuration = ControlCharacters.Clean(configuration.ApiDuration),
        RabbitmqExchange = ControlCharacters.Clean(configuration.RabbitmqExchange),
        ConsumerQueue = ControlCharacters.Clean(configuration.ConsumerQueue),
        ApiEndpoint = ControlCharacters.Clean(configuration.ApiEndpoint),
        PublishEventType = ControlCharacters.Clean(configuration.PublishEventType),
        ConsumeEventType = ControlCharacters.Clean(configuration.ConsumeEventType),
    };

    private static ContainerInfo? Container(ContainerInfo? container)
    {
        return container is null
            ? null
            : container with { Name = ControlCharacters.Clean(container.Name), Id = ControlCharacters.Clean(container.Id) };
    }

    /// <summary>A text the file may leave out (<c>null</c> at this JSON boundary), cleaned when it is there.</summary>
    private static string? Optional(string? text) => text is null ? null : ControlCharacters.Clean(text);
}
