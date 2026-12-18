using Microsoft.CodeAnalysis;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// The descriptor of PT0001. Its severity is set in .editorconfig.
/// </summary>
internal static class ArgumentsRule
{
    public const string Id = "PT0001";

    private const string HelpLink = "https://github.com/JoanComasFdz/reference-service-techstack-comparison/blob/main/performance-tester-dotnet/docs/coding-guidelines/project-rules.md#arguments";

    public static readonly DiagnosticDescriptor Descriptor = new(
        Id,
        title: "Name an argument that builds or computes something",
        messageFormat: "The argument is {0}: name it on the line above the call",
        category: "Readability",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "Code reads top to bottom. An argument that is an object creation, a call's result or a collection built inline has to be read from the inside out, so it gets its own line first, into a named value. Lambdas, simple expressions (variables, member access, literals, [], operators, nameof, typeof, default, string interpolation) and attribute arguments are allowed.",
        helpLinkUri: HelpLink);
}
