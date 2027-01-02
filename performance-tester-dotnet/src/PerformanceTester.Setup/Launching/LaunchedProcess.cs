using System.ComponentModel;
using System.Diagnostics;
using PerformanceTester.Functional;

namespace PerformanceTester.Setup.Launching;

/// <summary>
/// Starts one of a launch's commands, with the launch's environment, its output going to the launch's log file.
/// </summary>
internal static class LaunchedProcess
{
    /// <summary>
    /// <paramref name="command"/> started; a failure when it can't be (the program isn't found, the folder doesn't
    /// exist).
    /// </summary>
    public static Result<Process, string> Start(
        LaunchCommand command,
        IReadOnlyList<KeyValuePair<string, string>> environment,
        ServiceOutput output)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = ResolveProgram(command),
            WorkingDirectory = command.Folder.Value,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in command.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        output.Attach(process);
        var shown = Describe(command);
        output.Note($"$ {shown}");
        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is Win32Exception or DirectoryNotFoundException or InvalidOperationException)
        {
            process.Dispose();
            return new Result<Process, string>.Failure($"{shown} couldn't be started in {command.Folder}: {ex.Message}");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new Result<Process, string>.Success(process);
    }

    /// <summary>The command as a person would type it, for the log and for failures.</summary>
    public static string Describe(LaunchCommand command)
    {
        var arguments = command.Arguments.Select(QuoteIfNeeded);
        var joined = string.Join(' ', arguments);
        return joined.Length == 0 ? command.Command.Value : $"{command.Command.Value} {joined}";
    }

    /// <summary>
    /// A program given with a folder (<c>bin/service</c>, <c>./run.sh</c>) is relative to the command's folder; a bare
    /// name (<c>go</c>, <c>docker</c>) is looked up on the <c>PATH</c>.
    /// </summary>
    private static string ResolveProgram(LaunchCommand command)
    {
        var program = command.Command.Value;
        var hasFolder = program.Contains('/', StringComparison.Ordinal) || program.Contains('\\', StringComparison.Ordinal);
        return hasFolder && !Path.IsPathFullyQualified(program) ? Path.GetFullPath(program, command.Folder.Value) : program;
    }

    private static string QuoteIfNeeded(string argument)
    {
        var needsQuotes = argument.Length == 0 || argument.Any(char.IsWhiteSpace);
        return needsQuotes ? $"\"{argument}\"" : argument;
    }
}
