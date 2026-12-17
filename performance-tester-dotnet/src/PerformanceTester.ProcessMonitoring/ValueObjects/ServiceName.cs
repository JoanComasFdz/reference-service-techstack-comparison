using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.ValueObjects;

/// <summary>
/// The name of the service running in a process: the JAR, DLL or script it runs instead of "java", "dotnet"
/// or "python". Never empty, and always one line: the operating system allows any character but <c>/</c> in a file
/// name, line breaks included, so control characters become spaces (<see cref="ControlCharacters.Clean"/>).
/// </summary>
public sealed record ServiceName : NonEmptyString
{
    private ServiceName(string value) : base(value) { }

    /// <summary>The name of a service whose name is nothing but control characters.</summary>
    public static readonly ServiceName Unknown = new("unknown");

    /// <summary>
    /// Parses <paramref name="value"/>: each run of control characters becomes a space, then it is trimmed. Fails
    /// when nothing is left.
    /// </summary>
    public static Result<ServiceName, string> Parse(string value)
    {
        var cleaned = ControlCharacters.Clean(value);
        return Parse(cleaned, "Service name", v => new ServiceName(v));
    }

    /// <summary>
    /// Finds the service name in <paramref name="commandLine"/>, or returns <paramref name="operatingSystemName"/>
    /// (the name the operating system reports) when none is found. Pure.
    /// </summary>
    /// <param name="operatingSystemName">Name of the process executable, such as "java" or "python3".</param>
    /// <param name="commandLine">The process's command line arguments; empty when unknown.</param>
    public static ServiceName FromCommandLine(ServiceName operatingSystemName, IReadOnlyList<string> commandLine) =>
        FindCandidates(operatingSystemName.Value, commandLine)
            .Select(ControlCharacters.Clean)
            .Where(candidate => candidate.Length > 0)
            .Select(candidate => new ServiceName(candidate))
            .Append(operatingSystemName)
            .First();

    private static IEnumerable<string> FindCandidates(string baseProcessName, IReadOnlyList<string> commandLine)
    {
        if (commandLine.Count == 0)
        {
            return [];
        }

        if (IsNamed(baseProcessName, "java"))
        {
            var jarNames = FindJarNames(commandLine);
            var mainClassNames = FindMainClassNames(commandLine);
            return jarNames.Concat(mainClassNames);
        }

        if (IsNamed(baseProcessName, "dotnet"))
        {
            return FindArgumentNames(commandLine, ".dll");
        }

        if (baseProcessName.StartsWith("python", StringComparison.OrdinalIgnoreCase))
        {
            var scripts = commandLine.Where(argument => !argument.Contains("python"));
            return FindArgumentNames(scripts, ".py");
        }

        if (IsNamed(baseProcessName, "node") || IsNamed(baseProcessName, "bun"))
        {
            return FindArgumentNames(commandLine, ".js", ".ts", ".mjs");
        }

        var executableName = RemovePathAndExtension(commandLine[0]);
        return new[] { executableName }.Where(name => name.Length > 0);
    }

    private static IEnumerable<string> FindJarNames(IReadOnlyList<string> commandLine) =>
        commandLine
            .SelectMany((argument, index) => IsNamed(argument, "-jar") && index + 1 < commandLine.Count
                ? new[] { commandLine[index + 1] }
                : new[] { argument }.Where(a => !IsFlag(a) && HasExtension(a, ".jar")))
            .Select(RemovePathAndExtension);

    private static IEnumerable<string> FindMainClassNames(IReadOnlyList<string> commandLine) =>
        commandLine
            .Reverse()
            .Where(argument => !IsFlag(argument) && !argument.Contains('=') && argument.Contains('.'))
            .Select(qualifiedClassName => qualifiedClassName.Split('.')[^1]);

    private static IEnumerable<string> FindArgumentNames(IEnumerable<string> arguments, params string[] extensions) =>
        arguments
            .Where(argument => !IsFlag(argument) && extensions.Any(extension => HasExtension(argument, extension)))
            .Select(RemovePathAndExtension);

    private static bool IsNamed(string value, string name) =>
        value.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static bool IsFlag(string argument) => argument.StartsWith('-');

    private static bool HasExtension(string argument, string extension) =>
        argument.EndsWith(extension, StringComparison.OrdinalIgnoreCase);

    private static string RemovePathAndExtension(string path) => Path.GetFileNameWithoutExtension(path);
}
