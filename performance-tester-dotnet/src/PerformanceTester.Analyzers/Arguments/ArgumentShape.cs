namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// What an argument's expression is, as far as the Arguments rule cares.
/// </summary>
internal enum ArgumentShape
{
    /// <summary>Anything the rule allows: a variable, a member access, a literal, a lambda, text for people.</summary>
    Allowed,

    /// <summary><c>new T(…)</c>, <c>new(…)</c> or <c>new { … }</c>, also under an operator (<c>o ?? new T(…)</c>).</summary>
    ObjectCreation,

    /// <summary>One call, a call behind <c>await</c>, or a member read from one call's result.</summary>
    CallResult,

    /// <summary>A fluent chain: two or more calls, each on the previous one's result (<c>a.B().C()</c>), or a query expression.</summary>
    Chain,

    /// <summary>An operator, a cast, <c>??</c>, <c>?:</c>, <c>switch</c>, <c>with</c> or <c>checked</c> over a call's result or a query (<c>(int)Math.Ceiling(x)</c>).</summary>
    CallUnderOperator,

    /// <summary>A non-empty collection expression or an array creation, also under an operator.</summary>
    Collection,

    /// <summary>A value that changes on every read, anywhere in the argument: a new Guid, the clock, a random number.</summary>
    ImpureValue,
}
