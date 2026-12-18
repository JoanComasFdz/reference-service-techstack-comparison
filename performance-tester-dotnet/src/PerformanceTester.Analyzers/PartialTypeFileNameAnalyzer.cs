using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using PerformanceTester.Analyzers.FileNames;

namespace PerformanceTester.Analyzers;

/// <summary>
/// Reports a file whose first top-level type is partial and named differently from the file (PT0002): SA1649
/// for the partial types StyleCop skips, such as Dunet unions and classes with [GeneratedRegex].
/// Generated files are not analysed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PartialTypeFileNameAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(PartialTypeFileNameRule.Descriptor);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeFile);
    }

    private static void AnalyzeFile(SyntaxTreeAnalysisContext context)
    {
        // A tree with no file behind it (code built in memory) has no name to check.
        if (string.IsNullOrEmpty(context.Tree.FilePath))
        {
            return;
        }

        var root = context.Tree.GetCompilationUnitRoot(context.CancellationToken);
        var type = root.DescendantNodes(IsCompilationUnitOrNamespace).OfType<TypeDeclarationSyntax>().FirstOrDefault();
        if (type is null || !type.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return;
        }

        // A generic type is named without its parameters: Result<TSuccess, TFailure> lives in Result.cs.
        var typeName = type.Identifier.ValueText;
        var fileName = Path.GetFileNameWithoutExtension(context.Tree.FilePath);
        if (fileName == typeName)
        {
            return;
        }

        var location = type.Identifier.GetLocation();
        var shownFileName = Path.GetFileName(context.Tree.FilePath);
        var diagnostic = Diagnostic.Create(PartialTypeFileNameRule.Descriptor, location, typeName, shownFileName);
        context.ReportDiagnostic(diagnostic);
    }

    // Top-level types only: a union's nested cases are not looked at.
    private static bool IsCompilationUnitOrNamespace(SyntaxNode node) =>
        node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax;
}
