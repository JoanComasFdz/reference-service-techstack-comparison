using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: <c>TimeSpan.From…(…)</c> with literal arguments only (<c>TimeSpan.FromSeconds(5)</c>). C# has no
/// <c>TimeSpan</c> literal, so the rule treats this call as one.
/// </summary>
internal static class Durations
{
    public static bool IsLiteral(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return false;
        }

        var type = Spines.FindRightmostName(memberAccess.Expression);
        var method = memberAccess.Name.Identifier.ValueText;
        return type == "TimeSpan"
            && method.StartsWith("From", System.StringComparison.Ordinal)
            && invocation.ArgumentList.Arguments.All(argument => IsNumber(argument.Expression));
    }

    private static bool IsNumber(ExpressionSyntax expression) =>
        expression switch
        {
            LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NumericLiteralExpression),
            PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax literal } => literal.IsKind(SyntaxKind.NumericLiteralExpression),
            _ => false,
        };
}
