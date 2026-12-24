using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: "a short lambda may call a simple member". Inside a lambda, an argument may be one call on the lambda's own
/// parameter, or on a member or element of it, whose own arguments are simple; not a chain.
/// <c>candidate => new ServiceName(candidate.Trim())</c> and <c>parts => Pair(parts[0].Trim(), parts[1])</c> pass;
/// <c>path => IsMain(Path.GetFileName(path))</c> (a static call) and <c>line => Read(line.Trim().Split(' '))</c>
/// (a chain) don't.
/// </summary>
internal static class ShortLambdas
{
    public static bool IsSimpleMemberCall(InvocationExpressionSyntax invocation)
    {
        var lambda = invocation.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().FirstOrDefault();
        if (lambda is null || invocation.Expression is not MemberAccessExpressionSyntax memberAccess)
        {
            return false;
        }

        var parameters = ListParameters(lambda);
        var receiver = Spines.Of(memberAccess.Expression);
        var root = receiver[receiver.Count - 1];
        return root is IdentifierNameSyntax identifier
            && parameters.Contains(identifier.Identifier.ValueText)
            && receiver.All(node => node is IdentifierNameSyntax or MemberAccessExpressionSyntax or ElementAccessExpressionSyntax)
            && invocation.ArgumentList.Arguments.All(argument => IsSimple(argument.Expression));
    }

    private static IReadOnlyCollection<string> ListParameters(AnonymousFunctionExpressionSyntax lambda) =>
        lambda switch
        {
            SimpleLambdaExpressionSyntax simple => [simple.Parameter.Identifier.ValueText],
            ParenthesizedLambdaExpressionSyntax parenthesized => [.. parenthesized.ParameterList.Parameters.Select(parameter => parameter.Identifier.ValueText)],
            AnonymousMethodExpressionSyntax { ParameterList: { } list } => [.. list.Parameters.Select(parameter => parameter.Identifier.ValueText)],
            _ => [],
        };

    /// <summary>
    /// No call (but <c>nameof</c>), no construction and no collection anywhere in it.
    /// </summary>
    private static bool IsSimple(ExpressionSyntax expression) =>
        !expression.DescendantNodesAndSelf().Any(node => node switch
        {
            InvocationExpressionSyntax invocation => !Spines.IsNameOf(invocation),
            BaseObjectCreationExpressionSyntax or AnonymousObjectCreationExpressionSyntax => true,
            ArrayCreationExpressionSyntax or ImplicitArrayCreationExpressionSyntax => true,
            CollectionExpressionSyntax collection => collection.Elements.Count > 0,
            _ => false,
        });
}
