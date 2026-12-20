using Dunet;

namespace PerformanceTester.Functional;

/// <summary>
/// A discriminated union representing either a successful value or a typed failure.
/// Forces callers to explicitly handle both outcomes — no unchecked exceptions, no forgotten null checks.
/// <para>
/// <b>Type parameter guidelines:</b><br/>
/// - Use <c>string</c> as <typeparamref name="TFailure"/> for simple failure messages.<br/>
/// - Use a custom type (ideally a dunet <c>[Union]</c>) as <typeparamref name="TFailure"/> for structured errors.<br/>
/// - Use <see cref="Unit"/> as <typeparamref name="TSuccess"/> for operations that don't produce a meaningful value.
/// </para>
/// <para>
/// <b>Example — returning a Result:</b>
/// <code>
/// // Define a failure type with dunet for exhaustive matching:
/// [Union]
/// public partial record DivisionError
/// {
///     partial record DivideByZero;
///     partial record Overflow;
/// }
///
/// // Return Result instead of throwing:
/// using static Result&lt;double, DivisionError&gt;;
/// public static Result&lt;double, DivisionError&gt; Divide(double numerator, double denominator)
/// {
///     if (denominator == 0)
///     {
///         return new Failure(new DivisionError.DivideByZero());
///     }
///
///     var result = numerator / denominator;
///     return double.IsInfinity(result)
///         ? new Failure(new DivisionError.Overflow())
///         : new Success(result);
/// }
/// </code>
/// </para>
/// <para>
/// <b>Example — consuming a Result with Dunet's Match() method:</b>
/// <code>
/// var result = Divide(10, 0);
///
/// // The compiler ensures you handle all cases:
/// result.Match(
///     success: s => Console.WriteLine($"Got {s.Value}"),
///     failure: f => f.Error.Match(
///         divideByZero: _ => Console.WriteLine("Cannot divide by zero"),
///         overflow: _ => Console.WriteLine("Overflow")
///      )
/// );
/// </code>
/// </para>
/// </summary>
/// <typeparam name="TSuccess">The type of the value on success.</typeparam>
/// <typeparam name="TFailure">The type of the error on failure.</typeparam>
[Union]
public partial record Result<TSuccess, TFailure>
{
    /// <summary>Represents a successful outcome containing a <see cref="Success.Value"/>.</summary>
    partial record Success(TSuccess Value);

    /// <summary>Represents a failed outcome containing an <see cref="Failure.Error"/>.</summary>
    partial record Failure(TFailure Error);

    // Unsafe casts, so not public: callers use Match, the LINQ railway or a combinator (ValueOr, OrThrow, MapError, ...).
    // Validation reads SuccessValue after checking every input; Functional.Tests asserts with them.

    /// <summary>Returns true if this is a successful outcome.</summary>
    internal bool IsSuccess => this is Success;

    /// <summary>Returns true if this is a failed outcome.</summary>
    internal bool IsFailure => this is Failure;

    /// <summary>Gets the success value. Throws <see cref="InvalidCastException"/> if this is a Failure.</summary>
    internal TSuccess SuccessValue => ((Success)this).Value;

    /// <summary>Gets the failure error. Throws <see cref="InvalidCastException"/> if this is a Success.</summary>
    internal TFailure FailureError => ((Failure)this).Error;
}
