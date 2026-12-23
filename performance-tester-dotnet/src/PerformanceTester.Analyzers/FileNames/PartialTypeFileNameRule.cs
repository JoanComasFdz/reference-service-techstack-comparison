using Microsoft.CodeAnalysis;

namespace PerformanceTester.Analyzers.FileNames;

/// <summary>
/// The descriptor of PT0002. Its severity is set in .editorconfig.
/// </summary>
internal static class PartialTypeFileNameRule
{
    public const string Id = "PT0002";

    private const string HelpLink = "https://github.com/JoanComasFdz/reference-service-techstack-comparison/blob/main/performance-tester-dotnet/docs/coding-guidelines/architecture.md#files-and-folders";

    public static readonly DiagnosticDescriptor Descriptor = new(
        Id,
        title: "Name a partial type's file after it",
        messageFormat: "'{0}' is partial and lives in '{1}': name the file '{0}.cs'",
        category: "Files",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A file is named after its type. StyleCop's SA1649 checks that for every type except partial ones (Dunet unions, classes with [GeneratedRegex]); this rule checks those. A generic type's file is named without its type parameters.",
        helpLinkUri: HelpLink);
}
