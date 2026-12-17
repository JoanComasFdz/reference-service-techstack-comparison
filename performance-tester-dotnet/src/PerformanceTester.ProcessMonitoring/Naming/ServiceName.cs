namespace PerformanceTester.ProcessMonitoring.Naming;

/// <summary>
/// Finds a meaningful service name in a process's command line: the JAR, DLL or script it runs
/// instead of "java", "dotnet" or "python".
/// </summary>
internal static class ServiceName
{
    /// <summary>
    /// Returns the service name found in <paramref name="commandLine"/>, or
    /// <paramref name="baseProcessName"/> (the name the operating system reports) when none is found.
    /// </summary>
    /// <param name="baseProcessName">Name of the process executable, such as "java" or "python3".</param>
    /// <param name="commandLine">The process's command line arguments; empty when unknown.</param>
    public static string FromCommandLine(string baseProcessName, IReadOnlyList<string> commandLine) =>
        FindCandidates(baseProcessName, commandLine)
            .Append(baseProcessName)
            .First();

    private static IEnumerable<string> FindCandidates(string baseProcessName, IReadOnlyList<string> commandLine)
    {
        if (commandLine.Count == 0)
        {
            return [];
        }

        if (IsNamed(baseProcessName, "java"))
        {
            return FindJarNames(commandLine).Concat(FindMainClassNames(commandLine));
        }

        if (IsNamed(baseProcessName, "dotnet"))
        {
            return FindArgumentNames(commandLine, ".dll");
        }

        if (baseProcessName.StartsWith("python", StringComparison.OrdinalIgnoreCase))
        {
            return FindArgumentNames(commandLine.Where(argument => !argument.Contains("python")), ".py");
        }

        if (IsNamed(baseProcessName, "node") || IsNamed(baseProcessName, "bun"))
        {
            return FindArgumentNames(commandLine, ".js", ".ts", ".mjs");
        }

        return new[] { RemovePathAndExtension(commandLine[0]) }.Where(name => name.Length > 0);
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
