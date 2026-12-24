namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// How the queries of the Windows host are run: on Windows, and from WSL2, which can start Windows programs.
/// </summary>
internal static class PowerShell
{
    /// <summary>Windows PowerShell, found on the <c>PATH</c> (WSL2 adds Windows' folders to it).</summary>
    public const string FileName = "powershell.exe";

    /// <summary>The longest wait for a query.</summary>
    public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(10);

    /// <summary>The arguments that run <paramref name="command"/> without loading the user's profile.</summary>
    public static string FormatArguments(string command) => $"-NoProfile -Command \"{command}\"";
}
