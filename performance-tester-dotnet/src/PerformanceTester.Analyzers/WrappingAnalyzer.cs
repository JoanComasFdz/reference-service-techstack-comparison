using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using PerformanceTester.Analyzers.Wrapping;

namespace PerformanceTester.Analyzers;

/// <summary>
/// Reports a parameter or argument list wrapped neither all on one line nor one per line, and an expression body
/// that starts on the line after '=>' without only forwarding to a call (PT0003). See the Formatting rule in
/// docs/coding-guidelines/project-rules.md.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WrappingAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(WrappingRule.Descriptor);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeList,
            SyntaxKind.ArgumentList,
            SyntaxKind.ParameterList,
            SyntaxKind.AttributeArgumentList,
            SyntaxKind.BracketedParameterList,
            SyntaxKind.TypeParameterList,
            SyntaxKind.TypeArgumentList);
        context.RegisterSyntaxNodeAction(AnalyzeArrowClause, SyntaxKind.ArrowExpressionClause);
        context.RegisterSyntaxNodeAction(
            AnalyzeLambda,
            SyntaxKind.SimpleLambdaExpression,
            SyntaxKind.ParenthesizedLambdaExpression);
    }

    private static void AnalyzeList(SyntaxNodeAnalysisContext context)
    {
        var (open, items) = context.Node switch
        {
            BaseArgumentListSyntax arguments => (arguments.ChildTokens().First(), arguments.Arguments.Cast<SyntaxNode>()),
            BaseParameterListSyntax parameters => (parameters.ChildTokens().First(), parameters.Parameters.Cast<SyntaxNode>()),
            AttributeArgumentListSyntax attributeArguments => (attributeArguments.OpenParenToken, attributeArguments.Arguments.Cast<SyntaxNode>()),
            TypeParameterListSyntax typeParameters => (typeParameters.LessThanToken, typeParameters.Parameters.Cast<SyntaxNode>()),
            TypeArgumentListSyntax typeArguments => (typeArguments.LessThanToken, typeArguments.Arguments.Cast<SyntaxNode>()),
            _ => (default, Enumerable.Empty<SyntaxNode>()),
        };
        var itemLines = items.Select(item => StartLine(item.GetFirstToken())).ToImmutableArray();
        if (Wraps.IsAllOrNothing(itemLines, StartLine(open)))
        {
            return;
        }

        var location = context.Node.GetLocation();
        var diagnostic = Diagnostic.Create(WrappingRule.Descriptor, location, WrappingRule.ParametersMessage);
        context.ReportDiagnostic(diagnostic);
    }

    private static void AnalyzeArrowClause(SyntaxNodeAnalysisContext context)
    {
        var clause = (ArrowExpressionClauseSyntax)context.Node;
        Check(context, clause.ArrowToken, clause.Expression);
    }

    private static void AnalyzeLambda(SyntaxNodeAnalysisContext context)
    {
        var lambda = (LambdaExpressionSyntax)context.Node;
        if (lambda.ExpressionBody is null)
        {
            return;
        }

        Check(context, lambda.ArrowToken, lambda.ExpressionBody);
    }

    private static void Check(SyntaxNodeAnalysisContext context, SyntaxToken arrow, ExpressionSyntax body)
    {
        if (StartLine(arrow) == StartLine(body.GetFirstToken()) || IsOnlyForwarding(body))
        {
            return;
        }

        var location = body.GetLocation();
        var diagnostic = Diagnostic.Create(WrappingRule.Descriptor, location, WrappingRule.ExpressionBodyMessage);
        context.ReportDiagnostic(diagnostic);
    }

    // A member or lambda that only forwards to another call, a constructor, a collection or a query (awaited or not)
    // may break after '=>': each reads top to bottom on its own.
    private static bool IsOnlyForwarding(ExpressionSyntax body) =>
        body switch
        {
            InvocationExpressionSyntax
                or BaseObjectCreationExpressionSyntax
                or CollectionExpressionSyntax
                or QueryExpressionSyntax => true,
            AwaitExpressionSyntax awaited => IsOnlyForwarding(awaited.Expression),
            _ => false,
        };

    private static int StartLine(SyntaxToken token) => token.GetLocation().GetLineSpan().StartLinePosition.Line;
}
