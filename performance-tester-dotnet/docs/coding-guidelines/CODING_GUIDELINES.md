# Coding guidelines

Two files define how code in performance-tester-dotnet is written. Both are requirements.

| File | What it is | Edit it? |
|---|---|---|
| [coding-rules-csharp.md](coding-rules-csharp.md) | The baseline: the C# rules of the [Coding Playbook, Chapter 2](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/README.md), copied unchanged. Each rule links to the axiom that explains it. | No. Replace it with a newer copy from the playbook. |
| [project-rules.md](project-rules.md) | The project rules: slices, files, `Result`s, value objects, arguments, formatting, culture, tests and slice documentation, and the two exceptions to the baseline (forward-only processes are `Result` railways; absence is `Option<T>`). | Yes. |

In short: data is immutable records and Dunet unions. Business logic is pure static functions that take values and return values. Each slice's shell (its `BackgroundService`s, its public class, the CLI commands) is ordinary object-oriented code with constructor injection: it reads what it needs, calls the pure functions, and carries out what they decided. Expected failures are `Result`s, composed rather than checked. One type per file.
