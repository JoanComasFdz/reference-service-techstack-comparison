namespace PerformanceTester.Architecture.Tests;

/// <summary>A document of the tester (a Markdown file or a how-it-works page): its path relative to the tester's folder, with '/', and its text.</summary>
public sealed record DocFile(string RelativePath, string Text);
