namespace PerformanceTester.Architecture.Tests;

/// <summary>A project file under <c>src/</c>: its path relative to <c>src/</c>, with '/', and its XML.</summary>
public sealed record ProjectFile(string RelativePath, string Xml);
