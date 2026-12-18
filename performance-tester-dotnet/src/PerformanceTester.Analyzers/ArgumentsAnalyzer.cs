using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using PerformanceTester.Analyzers.Arguments;

namespace PerformanceTester.Analyzers;

/// <summary>
/// Reports an argument that builds or computes something (PT0001). See the Arguments rule in
/// docs/coding-guidelines/project-rules.md.
/// <para>
/// Shell: the compiler calls it for every argument; it reads whether the project is a test project
/// (<c>build_property.IsTestProject</c>, made visible by src/Directory.Build.props), <see cref="ArgumentShapes"/>
/// decides, and this class reports.
/// </para>
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArgumentsAnalyzer : DiagnosticAnalyzer
{
    private const string IsTestProjectKey = "build_property.IsTestProject";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(ArgumentsRule.Descriptor);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeArgument, SyntaxKind.Argument);
    }

    private static void AnalyzeArgument(SyntaxNodeAnalysisContext context)
    {
        var argument = (ArgumentSyntax)context.Node;
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        options.TryGetValue(IsTestProjectKey, out var isTestProject);
        var shape = string.Equals(isTestProject, "true", StringComparison.OrdinalIgnoreCase)
            ? ArgumentShapes.ClassifyInTests(argument)
            : ArgumentShapes.ClassifyInProduction(argument);
        if (shape == ArgumentShape.Allowed)
        {
            return;
        }

        var location = argument.Expression.GetLocation();
        var description = ArgumentShapes.Describe(shape);
        var diagnostic = Diagnostic.Create(ArgumentsRule.Descriptor, location, description);
        context.ReportDiagnostic(diagnostic);
    }
}
