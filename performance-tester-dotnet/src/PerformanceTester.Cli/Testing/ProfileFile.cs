namespace PerformanceTester.Cli.Testing;

/// <summary>A profile file as the test command read it.</summary>
/// <param name="Text">Its text, cleaned of control characters.</param>
/// <param name="Folder">The absolute path of the folder it is in, which its relative paths are relative to.</param>
internal sealed record ProfileFile(string Text, string Folder);
