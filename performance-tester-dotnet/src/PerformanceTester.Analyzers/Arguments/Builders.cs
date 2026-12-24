using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: the builder exception, a deliberate part of the rule. An argument is allowed when it is, or sits anywhere inside, a fluent
/// expression rooted at <c>new XBuilder(…)</c> or at a static call on a type whose name ends in <c>Builder</c>
/// (<c>SystemInfoBuilder.CreateDefault()</c>). Name-based on the type: a variable called <c>builder</c> doesn't count.
/// </summary>
internal static class Builders
{
    public static bool Enclose(ArgumentSyntax argument)
    {
        var expressions = argument.Expression
            .AncestorsAndSelf()
            .TakeWhile(node => node is not (StatementSyntax or MemberDeclarationSyntax))
            .OfType<ExpressionSyntax>();
        return expressions.Any(expression => IsRootedAtBuilder(expression));
    }

    private static bool IsRootedAtBuilder(ExpressionSyntax expression) =>
        expression is InvocationExpressionSyntax or MemberAccessExpressionSyntax or BaseObjectCreationExpressionSyntax
        && Spines.Of(expression).Any(node => IsBuilder(node));

    private static bool IsBuilder(ExpressionSyntax node) =>
        node switch
        {
            ObjectCreationExpressionSyntax creation => IsBuilderType(creation.Type),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess } => IsBuilderType(memberAccess.Expression),
            _ => false,
        };

    /// <summary>
    /// A type's name ends in "Builder" and starts with a capital: <c>SystemInfoBuilder</c>, not a local <c>builder</c>.
    /// </summary>
    private static bool IsBuilderType(ExpressionSyntax type)
    {
        var name = Spines.FindRightmostName(type);
        return name.Length > "Builder".Length
            && char.IsUpper(name[0])
            && name.EndsWith("Builder", System.StringComparison.Ordinal);
    }
}
