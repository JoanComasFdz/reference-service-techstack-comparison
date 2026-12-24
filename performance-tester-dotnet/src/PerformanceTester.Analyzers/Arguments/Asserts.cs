using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: what test projects may pass to xUnit's <c>Assert</c>. A chain (reading a value to check, such as
/// <c>json.GetProperty("a").GetDouble()</c>) and a condition with calls (<c>Math.Abs(avg - 827.6) &lt; 0.1</c>,
/// <c>!name.Contains('_')</c>) may be an argument of <c>Assert.*</c>; a single call may be the condition of
/// <c>Assert.True</c> or <c>Assert.False</c>. Anything else, such as the act inside <c>Assert.Equal</c>, is reported.
/// </summary>
internal static class Asserts
{
    public static bool Allow(ArgumentSyntax argument, ArgumentShape shape)
    {
        if (argument.Parent?.Parent is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess }
            || Spines.FindRightmostName(memberAccess.Expression) != "Assert")
        {
            return false;
        }

        var method = memberAccess.Name.Identifier.ValueText;
        return shape switch
        {
            ArgumentShape.Chain or ArgumentShape.CallUnderOperator => true,
            ArgumentShape.CallResult => method is "True" or "False",
            _ => false,
        };
    }
}
