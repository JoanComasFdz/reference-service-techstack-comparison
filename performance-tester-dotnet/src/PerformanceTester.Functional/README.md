# Functional

`Result<TSuccess, TFailure>`, `Option<T>`, `Unit` and their combinators: the types every other project uses for outcomes and absence. It references no other project and no package.

## Usage

- Absence is `Option<T>`; a failure that is a normal outcome is `Result<T, E>`; nothing to return but the outcome is `Result<Unit, E>`.
- Compose with `Match` and the combinators: LINQ's `Select` and `SelectMany` (a railway reads as `from … in … select`, also over `Task<Result<…>>`), `BindAsync`, `MapError`, `Ensure`, `Tap`, `ValueOr`, `OrThrow`. `IsSuccess` and the like are internal.
- `Validation.Combine` accumulates independent errors instead of stopping at the first; `Validation.All` does the same for a list of results of one type.
- `T?` from a framework becomes an `Option<T>` where it enters (`ToOption`).

How to use them is in [project-rules.md](../../docs/coding-guidelines/project-rules.md#results). A missing combinator is added here, with its test in `PerformanceTester.Functional.Tests`.
