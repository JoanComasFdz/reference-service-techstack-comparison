namespace PerformanceTester.Analyzers.Arguments;

/// <summary>
/// What an argument's expression is, as far as the Arguments rule cares.
/// </summary>
internal enum ArgumentShape
{
    /// <summary>Anything the rule allows: a variable, a member access, a literal, an operator, a lambda.</summary>
    Allowed,

    /// <summary><c>new T(…)</c>, <c>new(…)</c> or <c>new { … }</c>.</summary>
    ObjectCreation,

    /// <summary>A call, including a fluent chain, a call behind <c>await</c>, and a member read from a call's result.</summary>
    CallResult,

    /// <summary>A non-empty collection expression or an array creation.</summary>
    Collection,
}
