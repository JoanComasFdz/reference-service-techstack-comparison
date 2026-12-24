using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: values that change on every read, which the rule reports wherever they hide in an argument, inside text for
/// people and builders too: <c>Guid.NewGuid()</c>, <c>DateTime.Now</c>/<c>UtcNow</c>,
/// <c>DateTimeOffset.Now</c>/<c>UtcNow</c>, the tester's <c>RunClock.UtcNow</c> (and calls on them), <c>Random</c> (<c>Random.Shared</c>,
/// <c>new Random(…)</c>) and <c>Stopwatch.GetTimestamp()</c>. A clock property passed as it is
/// (<c>new CpuSample(time, RunClock.UtcNow)</c>) hides nothing and is allowed, as in the rule's own example.
/// </summary>
internal static class ImpureValues
{
    public static bool Hide(ExpressionSyntax expression)
    {
        if (IsReadAsItIs(expression))
        {
            return false;
        }

        var nodes = expression.DescendantNodesAndSelf(node => node is not AnonymousFunctionExpressionSyntax);
        return nodes.Any(node => IsImpure(node));
    }

    private static bool IsReadAsItIs(ExpressionSyntax expression) =>
        expression is MemberAccessExpressionSyntax memberAccess && IsImpureProperty(memberAccess);

    private static bool IsImpure(SyntaxNode node) =>
        node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess } => IsImpureCall(memberAccess),
            MemberAccessExpressionSyntax memberAccess => IsImpureProperty(memberAccess),
            ObjectCreationExpressionSyntax creation => Spines.FindRightmostName(creation.Type) == "Random",
            _ => false,
        };

    private static bool IsImpureCall(MemberAccessExpressionSyntax memberAccess)
    {
        var type = Spines.FindRightmostName(memberAccess.Expression);
        var member = memberAccess.Name.Identifier.ValueText;
        return (type, member) is ("Guid", "NewGuid") or ("Stopwatch", "GetTimestamp");
    }

    private static bool IsImpureProperty(MemberAccessExpressionSyntax memberAccess)
    {
        var type = Spines.FindRightmostName(memberAccess.Expression);
        var member = memberAccess.Name.Identifier.ValueText;
        return (type, member) is ("DateTime", "Now") or ("DateTime", "UtcNow") or ("DateTimeOffset", "Now") or ("DateTimeOffset", "UtcNow") or ("RunClock", "UtcNow")
            || type == "Random";
    }
}
