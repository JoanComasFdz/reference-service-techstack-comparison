using System.Reflection;

namespace PerformanceTester.Orchestration.Results;

/// <summary>Which tester ran: the report records it, and the run's first log line says it.</summary>
internal static class TesterVersion
{
    /// <summary>
    /// This tester's informational version: the SDK appends the commit it was built from ("1.0.0+f817ba8c…") when it
    /// builds from a git checkout.
    /// </summary>
    public static string Current { get; } =
        typeof(TesterVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";
}
