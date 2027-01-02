using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup.IntegrationTests.Infrastructure;

/// <summary>
/// Builds a <see cref="ServiceLaunch"/> whose service is a <c>sh</c> script, run in <paramref name="folder"/>: it
/// listens on no port, so only its output tells the launcher it is ready.
/// </summary>
public sealed class ServiceLaunchBuilder(string folder)
{
    private readonly List<LaunchCommand> _build = [];
    private readonly List<EnvironmentSetting> _environment = [];
    private string _script = "sleep 600";
    private Option<ReadyLine> _readyLine = new Option<ReadyLine>.None();
    private string _startTimeout = "10s";

    /// <summary>The service runs <paramref name="script"/>.</summary>
    public ServiceLaunchBuilder Running(string script)
    {
        _script = script;
        return this;
    }

    /// <summary>A build step runs <paramref name="script"/> before the service starts.</summary>
    public ServiceLaunchBuilder BuiltWith(string script)
    {
        var step = ToShellCommand(script);
        _build.Add(step);
        return this;
    }

    /// <summary>The service is ready once it prints <paramref name="line"/>.</summary>
    public ServiceLaunchBuilder ReadyWhenItPrints(string line)
    {
        var readyLine = ReadyLine.Parse(line).OrThrow();
        _readyLine = new Option<ReadyLine>.Some(readyLine);
        return this;
    }

    /// <summary>The service has <paramref name="timeout"/> (<c>1s</c>) to be ready.</summary>
    public ServiceLaunchBuilder WithStartTimeout(string timeout)
    {
        _startTimeout = timeout;
        return this;
    }

    /// <summary>The build steps and the service get <paramref name="name"/> set to <paramref name="value"/>.</summary>
    public ServiceLaunchBuilder WithEnvironment(string name, string value)
    {
        var variable = EnvironmentVariableName.Parse(name).OrThrow();
        var template = EnvironmentValue.Parse(value).OrThrow();
        var setting = new EnvironmentSetting(variable, template);
        _environment.Add(setting);
        return this;
    }

    /// <summary>The launch, for the service on port 8094 storing in <c>launch_db</c>.</summary>
    public ServiceLaunch Build()
    {
        var port = Port.Parse(8094).OrThrow();
        var database = DatabaseName.Parse("launch_db").OrThrow();
        var start = ToShellCommand(_script);
        var timeout = StartTimeout.Parse(_startTimeout).OrThrow();
        return new ServiceLaunch(port, database, _build, start, _environment, _readyLine, timeout);
    }

    private LaunchCommand ToShellCommand(string script)
    {
        var command = CommandName.Parse("sh").OrThrow();
        var workingFolder = WorkingFolder.Parse(folder).OrThrow();
        IReadOnlyList<string> arguments = ["-c", script];
        return new LaunchCommand(command, arguments, workingFolder);
    }
}
