using System.Reflection;
using System.Text.Json;

namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

/// <summary>
/// The folder the CLI writes its reports to (<c>test --results-folder</c>) and compares (<c>compare --folder</c>):
/// each scenario has its own, which doesn't exist until the CLI or a Given makes it.
/// </summary>
public sealed class ResultsFolder
{
    internal ResultsFolder(string path) => Path = path;

    /// <summary>Where it is, nested in folders that don't exist yet.</summary>
    public string Path { get; }

    /// <summary>It exists, with nothing in it.</summary>
    public void IsEmpty() => Directory.CreateDirectory(Path);

    /// <summary>It doesn't exist: nothing made it.</summary>
    public void IsMissing()
    {
    }

    /// <summary>It holds the reports of one finished test run (of the Go reference service).</summary>
    public void HasTheReportsOfATestRun()
    {
        Directory.CreateDirectory(Path);
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var name in assembly.GetManifestResourceNames().Where(name => name.StartsWith("Fixtures/", StringComparison.Ordinal)))
        {
            using var fixture = assembly.GetManifestResourceStream(name)!;
            using var file = File.Create(System.IO.Path.Combine(Path, name["Fixtures/".Length..]));
            fixture.CopyTo(file);
        }
    }

    /// <summary>The files in it.</summary>
    public Task<ResultsFolderSnapshot> ReadAsync()
    {
        var names = Directory.Exists(Path)
            ? Directory.GetFiles(Path).Select(System.IO.Path.GetFileName).OfType<string>().Order().ToList()
            : [];
        return Task.FromResult(new ResultsFolderSnapshot(names, names.Select(ReportFile.Read).ToList()));
    }

    /// <summary>The containers the RabbitMQ and PostgreSQL metrics reports say were monitored.</summary>
    public async Task<ContainerMetricsSnapshot> ReadContainerMetricsAsync()
    {
        var reports = Directory.Exists(Path)
            ? Directory.GetFiles(Path, "*.rabbitmq-metrics.json").Concat(Directory.GetFiles(Path, "*.postgres-metrics.json"))
            : [];
        var monitored = new List<MonitoredContainer>();
        foreach (var report in reports)
        {
            using var json = JsonDocument.Parse(await File.ReadAllTextAsync(report));
            var container = json.RootElement.GetProperty("container_info");
            monitored.Add(new MonitoredContainer(
                Container.Read(container.GetProperty("name").GetString() ?? string.Empty),
                container.GetProperty("id").GetString() ?? string.Empty,
                json.RootElement.GetProperty("summary").GetProperty("total_samples").GetInt32()));
        }

        return new ContainerMetricsSnapshot(monitored);
    }
}

/// <summary>The files as named on disk, and as the kind of report each is.</summary>
public sealed record ResultsFolderSnapshot(IReadOnlyList<string> FileNames, IReadOnlyList<ReportFile> Files);

public sealed record ContainerMetricsSnapshot(IReadOnlyList<MonitoredContainer> Containers);

/// <summary>A container as a metrics report names it: its name, its Docker id, how many samples it has.</summary>
public sealed record MonitoredContainer(Container Container, string Id, int Samples);
