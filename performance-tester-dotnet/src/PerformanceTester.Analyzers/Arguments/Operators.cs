using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: operators, casts, <c>??</c>, <c>?:</c>, <c>is</c>, <c>switch</c> expressions, <c>with</c> and
/// <c>checked</c>/<c>unchecked</c>, and what they compute from. Text for people is allowed whatever it calls: an
/// interpolated string, and <c>+</c> joining strings or interpolations.
/// </summary>
internal static class Operators
{
    public static bool IsOperator(ExpressionSyntax expression) =>
        expression is BinaryExpressionSyntax
            or PrefixUnaryExpressionSyntax
            or PostfixUnaryExpressionSyntax
            or CastExpressionSyntax
            or ConditionalExpressionSyntax
            or IsPatternExpressionSyntax
            or SwitchExpressionSyntax
            or WithExpressionSyntax
            or CheckedExpressionSyntax;

    /// <summary>
    /// True when a call (other than <c>nameof</c> or a <c>TimeSpan</c> literal) sits under the operator, looking through
    /// nested operators and parentheses, but not into text for people or lambdas.
    /// </summary>
    public static bool HaveCallBeneath(ExpressionSyntax expression)
    {
        var operands = ListOperands(expression);
        return operands.Any(operand => IsCallOrReadFromCall(operand));
    }

    /// <summary>
    /// What the operator computes from: its operands, and theirs while they are operators or parentheses, down to the
    /// first that is neither (<c>a ?? new P(1)</c> gives <c>a</c> and <c>new P(1)</c>). Text for people gives none:
    /// it is allowed whatever it holds. A <c>switch</c> expression gives its value, its arms and their <c>when</c>
    /// conditions; a <c>with</c> its source and the values it assigns.
    /// </summary>
    public static IEnumerable<ExpressionSyntax> ListOperands(ExpressionSyntax expression)
    {
        if (IsText(expression))
        {
            return [];
        }

        var children = ListChildren(expression);
        return children is null
            ? [expression]
            : children.SelectMany(child => ListOperands(child));
    }

    /// <summary>
    /// True when the argument belongs to a call made inside text for people: in an interpolation hole
    /// (<c>$"…{string.Join(", ", names.Select(…))}"</c>) or an operand of a <c>+</c> that joins text.
    /// </summary>
    public static bool EncloseInText(ArgumentSyntax argument)
    {
        var enclosing = argument
            .Ancestors()
            .TakeWhile(node => node is not (StatementSyntax or MemberDeclarationSyntax));
        return enclosing.Any(node => node is InterpolationSyntax || (node is BinaryExpressionSyntax binary && IsText(binary)));
    }

    /// <summary>
    /// Text for people: an interpolated string, or a <c>+</c> whose operands include a string literal or an
    /// interpolated string.
    /// </summary>
    public static bool IsText(ExpressionSyntax expression) =>
        expression switch
        {
            InterpolatedStringExpressionSyntax => true,
            BinaryExpressionSyntax binary when binary.IsKind(SyntaxKind.AddExpression) => HasTextOperand(binary),
            _ => false,
        };

    private static bool HasTextOperand(BinaryExpressionSyntax concatenation)
    {
        var operands = concatenation.DescendantNodesAndSelf(node => node is BinaryExpressionSyntax or ParenthesizedExpressionSyntax);
        return operands.Any(operand => operand is InterpolatedStringExpressionSyntax
            || operand.IsKind(SyntaxKind.StringLiteralExpression)
            || operand.IsKind(SyntaxKind.Utf8StringLiteralExpression));
    }

    /// <summary>The operands of an operator or of parentheses; null for anything else, which is an operand itself.</summary>
    private static IEnumerable<ExpressionSyntax>? ListChildren(ExpressionSyntax expression) =>
        expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => [parenthesized.Expression],
            BinaryExpressionSyntax binary => [binary.Left, binary.Right],
            PrefixUnaryExpressionSyntax prefix => [prefix.Operand],
            PostfixUnaryExpressionSyntax postfix => [postfix.Operand],
            CastExpressionSyntax cast => [cast.Expression],
            ConditionalExpressionSyntax conditional => [conditional.Condition, conditional.WhenTrue, conditional.WhenFalse],
            IsPatternExpressionSyntax isPattern => [isPattern.Expression],
            AwaitExpressionSyntax awaited => [awaited.Expression],
            CheckedExpressionSyntax checkedExpression => [checkedExpression.Expression],
            SwitchExpressionSyntax switchExpression => [switchExpression.GoverningExpression, .. switchExpression.Arms.SelectMany(arm => ListArmParts(arm))],
            WithExpressionSyntax with => [with.Expression, .. with.Initializer.Expressions.Select(assignment => ReadAssignedValue(assignment))],
            _ => null,
        };

    private static IEnumerable<ExpressionSyntax> ListArmParts(SwitchExpressionArmSyntax arm) =>
        arm.WhenClause is { } when ? [when.Condition, arm.Expression] : [arm.Expression];

    private static ExpressionSyntax ReadAssignedValue(ExpressionSyntax initializer) =>
        initializer is AssignmentExpressionSyntax assignment ? assignment.Right : initializer;

    private static bool IsCallOrReadFromCall(ExpressionSyntax expression)
    {
        var spine = Spines.Of(expression);
        return spine.Any(node => node is InvocationExpressionSyntax invocation && !Spines.IsNameOf(invocation) && !Durations.IsLiteral(invocation))
            || spine.OfType<ConditionalAccessExpressionSyntax>().Any(conditional => HaveCallBeneath(conditional.WhenNotNull));
    }
}
