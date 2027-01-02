using System;
using System.Collections.Generic;
using System.Linq;

namespace PerformanceTester.Functional;

/// <summary>
/// Accumulating validation for <see cref="Result{TSuccess,TFailure}"/>: every input is checked, and the value is
/// built only when all of them pass; otherwise the failure lists every input that failed, in the order given.
/// <para>
/// Use it where the inputs are independent (each option of a command, each value of a configuration). Where a step
/// needs the previous one's value, use the railway (<c>from ... in ... select</c>), which stops at the first failure.
/// </para>
/// <para>
/// <b>Example:</b>
/// <code>
/// var count = EventCount.Parse(options.Events);
/// var port = Port.Parse(options.Port);
/// var settings = Validation.Combine(count, port, (c, p) => new Settings(c, p));
/// // Both invalid: Failure(["Event count cannot be negative (got: -1)", "Port must be between 1 and 65535 (got: 0)"])
/// </code>
/// </para>
/// </summary>
public static class Validation
{

    /// <summary>
    /// <paramref name="build"/> from 2 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Func<A, B, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 3 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Func<A, B, C, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 4 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, D, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Result<D, TError> d,
        Func<A, B, C, D, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c), .. CollectErrors(d)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue, d.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 5 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, D, E, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Result<D, TError> d,
        Result<E, TError> e,
        Func<A, B, C, D, E, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c), .. CollectErrors(d), .. CollectErrors(e)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue, d.SuccessValue, e.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 6 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, D, E, F, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Result<D, TError> d,
        Result<E, TError> e,
        Result<F, TError> f,
        Func<A, B, C, D, E, F, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c), .. CollectErrors(d), .. CollectErrors(e), .. CollectErrors(f)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue, d.SuccessValue, e.SuccessValue, f.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 7 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, D, E, F, G, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Result<D, TError> d,
        Result<E, TError> e,
        Result<F, TError> f,
        Result<G, TError> g,
        Func<A, B, C, D, E, F, G, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c), .. CollectErrors(d), .. CollectErrors(e), .. CollectErrors(f), .. CollectErrors(g)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue, d.SuccessValue, e.SuccessValue, f.SuccessValue, g.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// <paramref name="build"/> from 8 independent results, or every one of their failures.
    /// </summary>
    public static Result<R, IReadOnlyList<TError>> Combine<A, B, C, D, E, F, G, H, R, TError>(
        Result<A, TError> a,
        Result<B, TError> b,
        Result<C, TError> c,
        Result<D, TError> d,
        Result<E, TError> e,
        Result<F, TError> f,
        Result<G, TError> g,
        Result<H, TError> h,
        Func<A, B, C, D, E, F, G, H, R> build)
    {
        IReadOnlyList<TError> errors = [.. CollectErrors(a), .. CollectErrors(b), .. CollectErrors(c), .. CollectErrors(d), .. CollectErrors(e), .. CollectErrors(f), .. CollectErrors(g), .. CollectErrors(h)];
        if (errors.Count > 0)
        {
            return new Result<R, IReadOnlyList<TError>>.Failure(errors);
        }

        var built = build(a.SuccessValue, b.SuccessValue, c.SuccessValue, d.SuccessValue, e.SuccessValue, f.SuccessValue, g.SuccessValue, h.SuccessValue);
        return new Result<R, IReadOnlyList<TError>>.Success(built);
    }

    /// <summary>
    /// The values of every result in <paramref name="results"/>, in order; or every failure among them, in order. For a
    /// list of independent inputs of the same kind, such as the placeholders of a template.
    /// </summary>
    public static Result<IReadOnlyList<T>, IReadOnlyList<TError>> All<T, TError>(IEnumerable<Result<T, TError>> results)
    {
        var all = results.ToList();
        IReadOnlyList<TError> errors = all.SelectMany(CollectErrors).ToList();
        if (errors.Count > 0)
        {
            return new Result<IReadOnlyList<T>, IReadOnlyList<TError>>.Failure(errors);
        }

        IReadOnlyList<T> values = all.Select(result => result.SuccessValue).ToList();
        return new Result<IReadOnlyList<T>, IReadOnlyList<TError>>.Success(values);
    }

    /// <summary>
    /// The failures of combined groups as one list, in order: for a <see cref="Combine{A,B,R,TError}"/> over results
    /// that are themselves combined.
    /// </summary>
    public static IReadOnlyList<TError> Flatten<TError>(IReadOnlyList<IReadOnlyList<TError>> groups) =>
        groups.SelectMany(group => group).ToList();

    /// <summary>The failure of <paramref name="result"/>, if it is one.</summary>
    private static IEnumerable<TError> CollectErrors<T, TError>(Result<T, TError> result)
    {
        return result is Result<T, TError>.Failure failure ? [failure.Error] : [];
    }
}
