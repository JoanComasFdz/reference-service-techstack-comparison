using Microsoft.CodeAnalysis;

namespace PerformanceTester.Analyzers.Wrapping;

/// <summary>
/// The descriptor of PT0003. Its severity is set in .editorconfig.
/// </summary>
internal static class WrappingRule
{
    public const string Id = "PT0003";

    public const string ParametersMessage = "Wrap these parameters all or nothing: all on one line, or one per line";

    public const string ExpressionBodyMessage = "Start the expression body on the line of '=>', or write a block body";

    private const string HelpLink = "https://github.com/JoanComasFdz/reference-service-techstack-comparison/blob/main/performance-tester-dotnet/docs/coding-guidelines/project-rules.md#formatting";

    public static readonly DiagnosticDescriptor Descriptor = new(
        Id,
        title: "Wrap parameters all or nothing, and keep an expression body on the line of '=>'",
        messageFormat: "{0}",
        category: "Formatting",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "A parameter or argument list is all on one line, or has one item per line; never several items on a continuation line. An expression body starts on the line of '=>', except one that only forwards to another call.",
        helpLinkUri: HelpLink);
}
