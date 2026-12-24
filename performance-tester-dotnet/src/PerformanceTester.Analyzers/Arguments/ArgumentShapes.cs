using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: decides from the syntax alone whether an argument breaks the Arguments rule.
/// The rule covers the arguments of a call, of <c>new</c> (also target-typed) and of a <c>base(…)</c> or
/// <c>this(…)</c> initialiser, including a record's primary constructor base. Not indexers, not attributes.
/// </summary>
internal static class ArgumentShapes
{
    /// <summary>
    /// The shape of <paramref name="argument"/> in production code, or <see cref="ArgumentShape.Allowed"/>.
    /// </summary>
    public static ArgumentShape ClassifyInProduction(ArgumentSyntax argument)
    {
        if (!IsChecked(argument))
        {
            return ArgumentShape.Allowed;
        }

        if (ImpureValues.Hide(argument.Expression))
        {
            return ArgumentShape.ImpureValue;
        }

        if (Builders.Enclose(argument) || Operators.EncloseInText(argument))
        {
            return ArgumentShape.Allowed;
        }

        return ClassifyExpression(argument.Expression);
    }

    /// <summary>
    /// The shape of <paramref name="argument"/> in a test project (<c>IsTestProject</c>): as in production, except
    /// what <see cref="Asserts"/> lets through in the arguments of <c>Assert.*</c>.
    /// </summary>
    public static ArgumentShape ClassifyInTests(ArgumentSyntax argument)
    {
        var shape = ClassifyInProduction(argument);
        if (Asserts.Allow(argument, shape))
        {
            return ArgumentShape.Allowed;
        }

        return shape;
    }

    /// <summary>
    /// The words that complete the diagnostic's message, "The argument is …".
    /// </summary>
    public static string Describe(ArgumentShape shape) =>
        shape switch
        {
            ArgumentShape.ObjectCreation => "an object creation",
            ArgumentShape.CallResult => "a call's result",
            ArgumentShape.Chain => "a chain of calls",
            ArgumentShape.CallUnderOperator => "an operator over a call's result",
            ArgumentShape.Collection => "a collection built inline",
            ArgumentShape.ImpureValue => "built from a value that changes on every read (a new Guid, the clock, a random number)",
            _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, "An allowed argument has no description."),
        };

    private static bool IsChecked(ArgumentSyntax argument) =>
        argument.Parent is ArgumentListSyntax
        {
            Parent: InvocationExpressionSyntax
                or BaseObjectCreationExpressionSyntax
                or ConstructorInitializerSyntax
                or PrimaryConstructorBaseTypeSyntax,
        };

    /// <summary>
    /// Looks through parentheses, <c>!</c>, <c>await</c> and <c>checked</c>/<c>unchecked</c>, so <c>(Foo())</c>,
    /// <c>await FooAsync()</c> and <c>checked(Foo())</c> are a call's result like <c>Foo()</c>. A query expression is
    /// a chain of calls written another way.
    /// </summary>
    private static ArgumentShape ClassifyExpression(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => ClassifyExpression(parenthesized.Expression),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => ClassifyExpression(suppressed.Operand),
            AwaitExpressionSyntax awaited => ClassifyExpression(awaited.Expression),
            CheckedExpressionSyntax checkedExpression => ClassifyExpression(checkedExpression.Expression),
            InvocationExpressionSyntax invocation => ClassifyCall(invocation),
            MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or ConditionalAccessExpressionSyntax => ClassifyRead(expression),
            BaseObjectCreationExpressionSyntax or AnonymousObjectCreationExpressionSyntax => ArgumentShape.ObjectCreation,
            CollectionExpressionSyntax collection when collection.Elements.Count > 0 => ArgumentShape.Collection,
            ArrayCreationExpressionSyntax { Initializer: null } => ArgumentShape.Collection,
            ArrayCreationExpressionSyntax array when array.Initializer.Expressions.Count > 0 => ArgumentShape.Collection,
            ImplicitArrayCreationExpressionSyntax => ArgumentShape.Collection,
            QueryExpressionSyntax => ArgumentShape.Chain,
            _ when Operators.IsText(expression) => ArgumentShape.Allowed,
            _ when Operators.IsOperator(expression) => ClassifyOperator(expression),
            _ => ArgumentShape.Allowed,
        };

    /// <summary>
    /// An operator over a call (or a query) is <see cref="ArgumentShape.CallUnderOperator"/>; otherwise one over a
    /// construction or a collection (<c>x &gt; 0 ? new P(1) : new P(2)</c>, <c>o ?? []</c> with elements) is that construction's shape.
    /// </summary>
    private static ArgumentShape ClassifyOperator(ExpressionSyntax expression)
    {
        if (Operators.HaveCallBeneath(expression))
        {
            return ArgumentShape.CallUnderOperator;
        }

        var operands = Operators.ListOperands(expression);
        var shapes = operands.Select(operand => ClassifyExpression(operand)).ToList();
        if (shapes.Contains(ArgumentShape.Chain))
        {
            // A query expression under the operator: calls, written as a query.
            return ArgumentShape.CallUnderOperator;
        }

        var built = shapes.Where(shape => shape is ArgumentShape.ObjectCreation or ArgumentShape.Collection);
        return built.DefaultIfEmpty(ArgumentShape.Allowed).First();
    }

    private static ArgumentShape ClassifyCall(InvocationExpressionSyntax invocation)
    {
        if (Spines.IsNameOf(invocation) || Durations.IsLiteral(invocation) || ShortLambdas.IsSimpleMemberCall(invocation))
        {
            return ArgumentShape.Allowed;
        }

        return ClassifyCalls(invocation);
    }

    /// <summary>
    /// A member or element read: from a call's result (<c>Foo().Value</c>, <c>a?.B()</c>) it is that call's shape;
    /// from a construction or a collection (<c>new X().Y</c>), that one's; otherwise a simple member access.
    /// </summary>
    private static ArgumentShape ClassifyRead(ExpressionSyntax read)
    {
        var spine = Spines.Of(read);
        var root = spine[spine.Count - 1];
        var calls = Spines.CountCalls(read);
        if (calls == 0)
        {
            return root is BaseObjectCreationExpressionSyntax or AnonymousObjectCreationExpressionSyntax or CollectionExpressionSyntax
                ? ClassifyExpression(root)
                : ArgumentShape.Allowed;
        }

        return ClassifyCalls(read);
    }

    private static ArgumentShape ClassifyCalls(ExpressionSyntax expression)
    {
        var calls = Spines.CountCalls(expression);
        return calls >= 2 ? ArgumentShape.Chain : ArgumentShape.CallResult;
    }
}
