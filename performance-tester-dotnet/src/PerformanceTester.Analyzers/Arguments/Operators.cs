using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// Pure: operators, casts, <c>??</c>, <c>?:</c> and <c>is</c> over calls. Text for people is allowed whatever it
/// calls: an interpolated string, and <c>+</c> joining strings or interpolations.
/// </summary>
internal static class Operators
{
    public static bool IsOperator(ExpressionSyntax expression) =>
        expression is BinaryExpressionSyntax
            or PrefixUnaryExpressionSyntax
            or PostfixUnaryExpressionSyntax
            or CastExpressionSyntax
            or ConditionalExpressionSyntax
            or IsPatternExpressionSyntax;

    /// <summary>
    /// True when a call (other than <c>nameof</c> or a <c>TimeSpan</c> literal) sits under the operator, looking through
    /// nested operators and parentheses, but not into text for people or lambdas.
    /// </summary>
    public static bool HaveCallBeneath(ExpressionSyntax expression)
    {
        if (IsText(expression))
        {
            return false;
        }

        return expression switch
        {
            ParenthesizedExpressionSyntax parenthesized => HaveCallBeneath(parenthesized.Expression),
            BinaryExpressionSyntax binary => HaveCallBeneath(binary.Left) || HaveCallBeneath(binary.Right),
            PrefixUnaryExpressionSyntax prefix => HaveCallBeneath(prefix.Operand),
            PostfixUnaryExpressionSyntax postfix => HaveCallBeneath(postfix.Operand),
            CastExpressionSyntax cast => HaveCallBeneath(cast.Expression),
            ConditionalExpressionSyntax conditional => HaveCallBeneath(conditional.Condition) || HaveCallBeneath(conditional.WhenTrue) || HaveCallBeneath(conditional.WhenFalse),
            IsPatternExpressionSyntax isPattern => HaveCallBeneath(isPattern.Expression),
            AwaitExpressionSyntax awaited => HaveCallBeneath(awaited.Expression),
            _ => IsCallOrReadFromCall(expression),
        };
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

    private static bool IsCallOrReadFromCall(ExpressionSyntax expression)
    {
        var spine = Spines.Of(expression);
        return spine.Any(node => node is InvocationExpressionSyntax invocation && !Spines.IsNameOf(invocation) && !Durations.IsLiteral(invocation))
            || spine.OfType<ConditionalAccessExpressionSyntax>().Any(conditional => HaveCallBeneath(conditional.WhenNotNull));
    }
}
