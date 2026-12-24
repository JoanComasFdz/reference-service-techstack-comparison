using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: the spine of an expression, the receivers it is read from left to right. In <c>a.B().C[0].D()</c> the spine is
/// <c>a.B().C[0].D()</c>, <c>a.B().C[0].D</c>, <c>a.B().C[0]</c>, <c>a.B().C</c>, <c>a.B()</c>, <c>a.B</c>, <c>a</c>.
/// </summary>
internal static class Spines
{
    public static IReadOnlyList<ExpressionSyntax> Of(ExpressionSyntax expression)
    {
        var spine = new List<ExpressionSyntax>();
        var current = expression;
        while (current is not null)
        {
            spine.Add(current);
            current = FindReceiver(current);
        }

        return spine;
    }

    /// <summary>
    /// The calls on the spine, <c>nameof</c> left out. Two or more make a chain. After <c>?.</c> the calls of the
    /// part that runs when the value isn't null count too.
    /// </summary>
    public static int CountCalls(ExpressionSyntax expression)
    {
        var spine = Of(expression);
        var calls = spine.Count(node => node is InvocationExpressionSyntax invocation && !IsNameOf(invocation));
        var bound = spine.OfType<ConditionalAccessExpressionSyntax>().Sum(conditional => CountCalls(conditional.WhenNotNull));
        return calls + bound;
    }

    /// <summary>
    /// <c>nameof(x)</c> parses as a call; it is a compile-time constant. A method named <c>nameof</c> would be
    /// mistaken for it, which no code here has.
    /// </summary>
    public static bool IsNameOf(InvocationExpressionSyntax invocation) =>
        invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" };

    /// <summary>
    /// The rightmost identifier of a name or of a member access made of names: <c>Builders.SystemInfoBuilder</c> is
    /// "SystemInfoBuilder", <c>List&lt;int&gt;</c> is "List". Empty for anything else.
    /// </summary>
    public static string FindRightmostName(ExpressionSyntax expression) =>
        expression switch
        {
            SimpleNameSyntax name => name.Identifier.ValueText,
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
            _ => string.Empty,
        };

    private static ExpressionSyntax? FindReceiver(ExpressionSyntax expression) =>
        expression switch
        {
            InvocationExpressionSyntax invocation => invocation.Expression,
            MemberAccessExpressionSyntax memberAccess => memberAccess.Expression,
            ElementAccessExpressionSyntax elementAccess => elementAccess.Expression,
            ConditionalAccessExpressionSyntax conditionalAccess => conditionalAccess.Expression,
            ParenthesizedExpressionSyntax parenthesized => parenthesized.Expression,
            _ => null,
        };
}
