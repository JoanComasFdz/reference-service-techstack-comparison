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
            var filePath = System.IO.Path.Combine(Path, name["Fixtures/".Length..]);
            using var file = File.Create(filePath);
            fixture.CopyTo(file);
        }
    }

    /// <summary>The files in it.</summary>
    public Task<ResultsFolderSnapshot> ReadAsync()
    {
        var names = Directory.Exists(Path)
            ? Directory.GetFiles(Path).Select(System.IO.Path.GetFileName).OfType<string>().Order().ToList()
            : [];
        var files = names.Select(ReportFile.Read).ToList();
        var snapshot = new ResultsFolderSnapshot(names, files);
        return Task.FromResult(snapshot);
    }

    private IEnumerable<string> MetricsReports()
    {
        if (!Directory.Exists(Path))
        {
            return [];
        }

        var rabbitMqReports = Directory.GetFiles(Path, "*.rabbitmq-metrics.json");
        var postgresReports = Directory.GetFiles(Path, "*.postgres-metrics.json");
        return rabbitMqReports.Concat(postgresReports);
    }

    /// <summary>The containers the RabbitMQ and PostgreSQL metrics reports say were monitored.</summary>
    public async Task<ContainerMetricsSnapshot> ReadContainerMetricsAsync()
    {
        var monitored = new List<MonitoredContainer>();
        foreach (var report in MetricsReports())
        {
            var text = await File.ReadAllTextAsync(report);
            using var json = JsonDocument.Parse(text);
            var container = json.RootElement.GetProperty("container_info");
            var name = container.GetProperty("name").GetString() ?? string.Empty;
            var shownContainer = Container.Read(name);
            var id = container.GetProperty("id").GetString() ?? string.Empty;
            var samples = json.RootElement.GetProperty("summary").GetProperty("total_samples").GetInt32();
            var monitoredContainer = new MonitoredContainer(shownContainer, id, samples);
            monitored.Add(monitoredContainer);
        }

        return new ContainerMetricsSnapshot(monitored);
    }
}
