# Project rules

What performance-tester-dotnet adds to [coding-rules-csharp.md](coding-rules-csharp.md), the baseline, and the few places it departs from it. How the code is cut into projects and folders is in [architecture.md](architecture.md); test rules are in [testing-rules.md](testing-rules.md). Where code disagrees with these files, the code is wrong, unless an exception below covers it.

## Exceptions to the baseline

- **Absence is `Option<T>`** (`PerformanceTester.Functional`), not `T?`. `T?` stays at framework boundaries, where an API returns or expects `null`; convert where the value enters the slice's own code. Reporting's plain-number types are the report file's shape, so they keep `T?` for an unknown number, as the JSON's `null`, and so do the `Summaries/` functions that compute their fields; the comparison turns them into `Option` where it reads them. `K6OutputLines`' buffer returns `string?` from `TakeLine` and `TakeRest`, as `ReadLine` does: it runs on every line k6 writes.
- **E2E scenarios may pass several arguments on one continuation line,** so the call reads like the command a user types ([E2E rules](../../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md)).
- **Two `InternalsVisibleTo` grants go to a component-test project:** SystemMonitoring's, so its tests drive the internal `PowerShellSession` against a real PowerShell, and Reporting's, so its tests build a report's summary with the internal `Summaries/`.
- **`PerformanceTester.Analyzers` follows Roslyn's conventions** (visitor classes, `switch` over syntax kinds), not the data and pure-function rules: Roslyn's API shapes that code.

## Duplication

- **Orchestration's step-by-step code may repeat.** The baseline's sharing rule applies everywhere else.

## Names

- **A helper that logs and returns an outcome is named after the outcome** (`Succeed`, `FailNotFound`), as the baseline's rule on logging in names asks.
- **A `[GeneratedRegex]` method is named after what it matches** (`PidPattern`, `TestAbortedLine`), as a constant is.
- **A phase of the run is `Run` and its name** (`RunEventTestAsync`, `RunWarmupAsync`); a part of one gets its own verb (`WarmUpDockerAsync`).

## Loops

- **A long-running loop is a Stateful Shell** ([Axiom 28](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-28-stateful-shell.md)): the monitors, the event tracker, the warmup batches and the progress line. Each turn gathers what the current state needs, calls a pure `Decide(state, observation)` that returns the next step and an action union, and carries those out. The shell has no `if` on what it observed. ProcessMonitoring's `Sampler` is the reference.
- **"The first one that works" is a lazy async query,** not a loop: `ToAsyncEnumerable()`, then `Select` or `Where` with the effect, then `FirstOrDefaultAsync` (`ServiceDiscovery.FindFirstAsync`, `ApiLoadTester.FindK6Async`). The next candidate runs only when the ones before it failed.
- **A loop inside one call stays a plain loop** when its shape is one LINQ doesn't name: waiting between attempts (`Retry`), counting failures in a row (`ApiWarmup`), sending in batches (`EventPublisher`).

## Results

- **`Result` and `Option` come from `PerformanceTester.Functional`.** Use `Match` or the combinators (`ValueOr`, `OrThrow`, `MapError`, `Ensure`, `Tap`, the LINQ railway); `IsSuccess` and the like are internal. A missing combinator is added to `Functional`.
- **The baseline's `Map` and `Bind` are LINQ's `Select` and `SelectMany`,** so a railway reads as a query (`from … in … select`); `BindAsync` chains a step that returns a `Task<Result>`.
- **A side effect on one case is `Tap`,** not a `Match` with an empty arm.
- **`using static` shortens construction** in a file that builds `Result`s: `using static PerformanceTester.Functional.Result<System.TimeSpan, DurationParseError>;` then `return new Success(…)`. Fully qualify the types.

## Value objects

- **Every primitive with a rule is a value object,** measured numbers, configuration and names included. A primitive with no rule (a timestamp, a raw CPU time) stays primitive.
- **The boundary is a slice's public API:** its records hold value objects; a step's internal record may stay primitive. Reporting's types are plain numbers, the report files' shape.
- **No back doors.** A value derived from a valid one comes from an operation that can't fail (`SampleCount.Zero`, `count.Next()`). A value whose source guarantees the rule is `Parse(…).OrThrow()`, with a comment that says why it can't fail; tests build values the same way. Input that can be invalid is parsed and its `Result` composed.
- **A pure function that builds a value object may be a static method on it** (`ServiceName.FromCommandLine`).
- **`ToString()` returns the underlying value;** unwrap `.Value` only where a primitive-typed API needs it.
- **Identical validation is shared through a family:** a non-sealed base record with a `protected` constructor and `protected static Parse<T>`, and one `sealed record` per concept, when the concepts could be swapped by mistake. The base is `abstract`.

## Shell classes

- **Don't null-check what DI provides.**
- **Return early** with guard clauses.
- **Cancellation follows the baseline:** a long-running loop ends normally, one-shot work lets the exception propagate. The test is whether anyone uses what was done so far: a monitor's samples are used, half a tracked event count isn't (`EventConsumer.TrackEventsAsync` throws).
- **A loop wraps each framework wait once,** where it is called (`ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing)`, `AwaitCancellationAsNoneAsync()`), and returns what was gathered. A fault is rethrown.
- **The run's cancellation throws** `OperationCanceledException`, documented with `<exception>`; only the CLI catches it, to report the command as cancelled.
- **The one catch-all** fails whoever waits on the work (a `TaskCompletionSource`) and rethrows.

## Logging

- **A log event is a `[LoggerMessage]` method.** A class with up to 5 keeps them as `private partial void Log…`, in one block at the top of the class, before its fields, never interleaved with the code that calls them. A class with 6 or more moves them to a sibling file, `<Class>Logs.cs`: an `internal static partial class <Class>Logs` of `ILogger` extension methods, called as `_logger.LogRunStarting(…)` (`OrchestratorLogs`, `ApiLoadTesterLogs`).
- **Two log events never share a text,** so a search for a line's text finds one function, and the baseline's one caller is the place: say what differs (`RabbitMQ publisher connection was already closed`, `… consumer …`). (checked)
- **A run's first line says what ran:** `LogRunStarting` carries the tester's version and the settings that change the result, never a connection string. Its last line says how it ended: `LogRunCompleted`, `LogRunFailed`, or `LogRunCancelled`, which the Orchestrator writes and rethrows, because the CLI only shows a cancellation and the run's id is in the log context only there.
- **A field's name says its unit** when it has one (`{DurationSeconds}`, `{TimeoutSeconds}`); a value object field logs its `ToString()`, which never shows a password.
- **A failure a slice returns is logged once,** by the Orchestrator's `LogRunFailed` where the run ends; the slice doesn't log it too. A failure the slice handles itself (a retry, a skipped read) is logged by the slice.
- **The log file adds the run and the phase** to every line of a test run (`[run <id>] [<Phase>]`, from the `TestRunId` and `Phase` the Orchestrator pushes into the log context); the terminal shows the line without them.
- **A log that can't be written never ends a command.** Serilog drops a line its sink can't write; `Program` records the first such failure from Serilog's `SelfLog`, catches the `IOException` closing the log can throw (a full disk), keeps the command's exit code and ends with one `[WARN]` line.

## Arguments

Code reads top to bottom, so an argument that computes something gets its own line first, in tests too. This widens the baseline's "gather, decide and act never share a line".

- **No construction, call result, built collection or value that changes on every read (`Guid.NewGuid()`, `RunClock.UtcNow`, …) as an argument,** nor any of them under an operator in an argument. Name it first. (checked: PT0001, whose README lists what it allows)
- **Allowed:** fluent chains as statements, lambdas, simple expressions, text for people, `TimeSpan.From…` with literals, xUnit `Assert` arguments, builders' fluent expressions, a returned construction, attribute and indexer arguments.
- **A named value sits right above the line that uses it,** with no blank line between; several form one block above the call. In a test, build the expected value first, so the act and its assertion sit together.
- **A member that only names a value sits right above the member that uses it.**
- **A match arm that would break a rule becomes a small named method.**

## Formatting

- **Always braces,** guard clauses included. (checked)
- **A blank line after a block,** before the next statement. (checked)
- **Never two blank lines in a row.** (checked)
- **Parameters wrap all or nothing:** all on one line, or one per line. (checked)
- **An expression body starts on the line of `=>`;** otherwise write a block body. A body that only forwards to a call or a constructor, or is a collection or a query, may start on the next line. (checked)
- **`dotnet format --verify-no-changes` passes.** (checked)

## Culture and time

- **Measurements read one clock, `RunClock.UtcNow`;** a duration is the difference of two readings, never a `Stopwatch`. Only labels read the system clock (the CloudEvent's `time`, when a comparison was generated). (checked)
- **Report file names and `test_date` are UTC;** log lines use local time.
- **Text for people and files uses `CultureInfo.InvariantCulture`.**
- **Text from outside is cleaned once, where it enters,** with `ControlCharacters.Clean`.

## Documentation

- **Public members of the data-collection slices, Setup and Infrastructure have XML doc comments.** (checked: CS1591)
- **Each slice has a README and a `how-it-works.html`;** a change to a slice's behaviour or structure updates both in the same PR. How to write the page: the `how-it-works-page` skill (`.claude/skills/how-it-works-page/SKILL.md`).

## What the build checks

None of these is suppressed or baselined: fix the code.

| Rule | Check |
| --- | --- |
| Arguments | PT0001 (`src/PerformanceTester.Analyzers`) |
| One type per file, named after it | StyleCop SA1402, SA1649; PT0002 for `partial` types |
| A folder is a namespace | IDE0130 |
| Braces | `csharp_prefer_braces = true:warning` |
| A blank line after a block | IDE2003 |
| Never two blank lines in a row | IDE2000 |
| Wrapping, expression bodies | PT0003 |
| Slice references, transitive references | `Architecture.Tests`: `SliceReferences` |
| Infrastructure references no package | `Architecture.Tests`: `KernelPackages` |
| Tests mirror folders; no test project references another | `Architecture.Tests`: `TestFolders`, `TestProjectReferences` |
| No warning properties in projects | `Architecture.Tests`: `WarningSettings` |
| One clock for measurements | `Architecture.Tests`: `WallClockReads` |
| Two log events never share a text | `Architecture.Tests`: `LogTexts` |
| Docs name only `.cs` files that exist | `Architecture.Tests`: `DocReferences` |
| XML doc comments | CS1591 with `GenerateDocumentationFile` |
| Formatting | `dotnet format --verify-no-changes` in CI |

Everything else is checked in review.
