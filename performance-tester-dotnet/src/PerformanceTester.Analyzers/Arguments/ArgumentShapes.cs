using System;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: decides from the syntax alone whether an argument breaks the Arguments rule.
/// </summary>
internal static class ArgumentShapes
{
    /// <summary>
    /// The shape of <paramref name="argument"/>, or <see cref="ArgumentShape.Allowed"/> when the rule doesn't apply:
    /// the rule covers the arguments of a call, of <c>new</c> (also target-typed) and of a <c>base(…)</c> or
    /// <c>this(…)</c> initialiser, including a record's primary constructor base. Not indexers, not attributes.
    /// </summary>
    public static ArgumentShape Classify(ArgumentSyntax argument)
    {
        if (!IsChecked(argument))
        {
            return ArgumentShape.Allowed;
        }

        return ClassifyExpression(argument.Expression);
    }

    /// <summary>
    /// The words that complete the diagnostic's message, "The argument is …".
    /// </summary>
    public static string Describe(ArgumentShape shape) =>
        shape switch
        {
            ArgumentShape.ObjectCreation => "an object creation",
            ArgumentShape.CallResult => "a call's result",
            ArgumentShape.Collection => "a collection built inline",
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
    /// Looks through parentheses, <c>!</c> and <c>await</c>, and down a member access to the value it reads from,
    /// so <c>(Foo())</c>, <c>await FooAsync()</c> and <c>Foo().Value</c> are a call's result like <c>Foo()</c>.
    /// </summary>
    private static ArgumentShape ClassifyExpression(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => ClassifyExpression(parenthesized.Expression),
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } suppressed => ClassifyExpression(suppressed.Operand),
            AwaitExpressionSyntax awaited => ClassifyExpression(awaited.Expression),
            MemberAccessExpressionSyntax memberAccess => ClassifyExpression(memberAccess.Expression),
            ElementAccessExpressionSyntax elementAccess => ClassifyExpression(elementAccess.Expression),
            ConditionalAccessExpressionSyntax conditionalAccess => ClassifyConditionalAccess(conditionalAccess),
            InvocationExpressionSyntax invocation when IsNameOf(invocation) => ArgumentShape.Allowed,
            InvocationExpressionSyntax => ArgumentShape.CallResult,
            BaseObjectCreationExpressionSyntax or AnonymousObjectCreationExpressionSyntax => ArgumentShape.ObjectCreation,
            CollectionExpressionSyntax collection when collection.Elements.Count > 0 => ArgumentShape.Collection,
            ArrayCreationExpressionSyntax { Initializer: null } => ArgumentShape.Collection,
            ArrayCreationExpressionSyntax array when array.Initializer.Expressions.Count > 0 => ArgumentShape.Collection,
            ImplicitArrayCreationExpressionSyntax => ArgumentShape.Collection,
            _ => ArgumentShape.Allowed,
        };

    /// <summary>
    /// <c>a?.B()</c> is a call's result, and so is <c>Foo()?.B</c>; <c>a?.B</c> is a member access.
    /// </summary>
    private static ArgumentShape ClassifyConditionalAccess(ConditionalAccessExpressionSyntax conditionalAccess)
    {
        var receiver = ClassifyExpression(conditionalAccess.Expression);
        if (receiver != ArgumentShape.Allowed)
        {
            return receiver;
        }

        return ClassifyBinding(conditionalAccess.WhenNotNull);
    }

    /// <summary>
    /// The part after <c>?.</c>: a call anywhere in it makes the whole a call's result.
    /// </summary>
    private static ArgumentShape ClassifyBinding(ExpressionSyntax binding) =>
        binding switch
        {
            InvocationExpressionSyntax => ArgumentShape.CallResult,
            ConditionalAccessExpressionSyntax nested => ClassifyConditionalAccess(nested),
            MemberAccessExpressionSyntax memberAccess => ClassifyBinding(memberAccess.Expression),
            ElementAccessExpressionSyntax elementAccess => ClassifyBinding(elementAccess.Expression),
            _ => ArgumentShape.Allowed,
        };

    /// <summary>
    /// <c>nameof(x)</c> parses as a call; it is a compile-time constant. A method named <c>nameof</c> would be
    /// mistaken for it, which no code here has.
    /// </summary>
    private static bool IsNameOf(InvocationExpressionSyntax invocation) =>
        invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" };
}
