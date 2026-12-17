# Coding guidelines

Two files define how code in performance-tester-dotnet is written. Both are requirements, not suggestions.

| File | What it is | Edit it? |
|---|---|---|
| [coding-rules-csharp.md](coding-rules-csharp.md) | **The baseline.** The C# rules of the [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), copied unchanged. Each rule links to the axiom that explains it. | No. Replace it with a newer copy from the playbook. |
| [project-rules.md](project-rules.md) | **Project rules.** How slices, files, `Result`s, value objects, formatting, tests and slice documentation work in this repository, and the two exceptions to the baseline: forward-only processes are `Result` railways, and absence is `Option<T>`. | Yes. |

The formatting rules referenced from the project rules are in [06-formatting/](06-formatting/).

## In one paragraph

Data is immutable records and Dunet unions. Business logic is pure static functions that take values and return values. Each slice's shell (its `BackgroundService`s, its public class, the CLI commands) is ordinary object-oriented code with constructor injection: it reads what it needs, calls the pure functions, and carries out what they decided. Expected failures are `Result`s, composed rather than checked. One type per file.

## Background

The rules replace an earlier set of 37 guidelines that injected dependencies as named delegates and grouped code into "module" static classes. Why that changed, and the order in which the code is being migrated, is in [2026-12-16-functional-architecture-plan.md](../plans/2026-12-16-functional-architecture-plan.md). Older plans in `docs/plans/` refer to guideline numbers (01-01 … 05-06) that no longer exist; they are kept as history.
