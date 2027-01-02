# Rule checks: what the build can check

Every rule the tester's code follows, with how it is checked today, the strongest check that could hold it, and what that check finds. Measured on main `7a11d72` (28 Dec 2026); the numbers are from then and go stale as the code changes. This is a working list, not a rule file: the rules themselves are in [CODING_GUIDELINES.md](CODING_GUIDELINES.md).

## Status (2 Jan 2027)

- **Where the work continues:** branch `claude/categorize-tester-rules`, the branch of the PR that added this file. Each decided check becomes its own small PR from `main` that adds the check and fixes its hits. This is background work.
- **Verdict:** the code is consistent. Every rule the build checks holds. The new checks find 37 places, 5 of them in production code. The larger numbers (about 80 members for extension methods, 19 helpers for strict static classes) come from stricter rules Joan chose, so they are refactors, not drift.
- **Decided by Joan** (the ✅ column): data and behaviour apart (extension methods, never extension properties), verbs for functions, a primitive with rules is a value object (checked-then-rejected analyzer), `Parse` (one parameter, allowed calls only), different data per case is a union (shape and reading checks).
- **Chosen, check not yet decided:** a pure function is static in a static class, read strictly (private pure helpers in a shell class move to a static class too).
- **Still open:** the packages under "Proposed checks", decisions 1 to 7, the duplication wording, and which of the remaining review rows stay human review.
- **Logging rules are frozen:** listed here only so the checks can keep them as they are.

## Categories

Each rule goes in the first category that can hold it. The list splits “static analysis” in two, because turning on an existing analyzer is a one-line config change, while our own analyzer is code to write, test and keep.

1. **Compiler and types.** Breaking the rule doesn’t compile (an `internal` member, a private constructor, a generated union).
2. **Existing analyzer.** A .NET (CA, IDE) or StyleCop rule, switched on in `.editorconfig` or `StyleCop.globalconfig`.
3. **Own analyzer.** A `PT` rule in `PerformanceTester.Analyzers`, for how a line of code is written.
4. **Architecture test.** A test in `PerformanceTester.Architecture.Tests` over project files, the source tree, the compiled assemblies or the docs: what references what, what is public, where things live, how things are named.
5. **Review only.** The rule needs judgement.

A sixth bucket, **process**, holds the CLAUDE.md rules about branches and PRs: they govern how work is shipped, not the code.

**The precision bar for a new check:** it flags nothing in correct code today, or its exceptions are named in the check itself with a reason, at most about three, as `WallClockReads.Allowed` does. A check that needs more exceptions than that stays in review. Every number below was measured on main `7a11d72` (28 Dec): .NET analyzers by building the solution with the rule switched on, the rest by scanning the source. A scan only estimates; a Roslyn or reflection check would be exact, and the scans’ false alarms are named where they occurred.

## The baseline (coding-rules-csharp.md)

Of the 38 rows (a few group related rules), 3 are already enforced by the compiler, 14 can gain a check in whole or in part, and 21 stay review only. “Hits” is what the check would flag on main today.

| Decided | Rule | Today | Strongest | Check and hits today |
| --- | --- | --- | --- | --- |
|  | Data is immutable records | Review | Own analyzer | No `set` accessor, no `List`/`Dictionary`/array property in a record. 0 hits |
| ✅ | Business logic never mixes data and behaviour | Review | Own analyzer: behaviour on data moves to extension methods, never extension properties | Structural rule in “Data and behaviour apart”: **29 types** flagged today, about 80 members that move to extension members |
| ✅ | Nouns for data, verbs for functions | Review | Split | Functions: own analyzer with a verb list, 0 hits; Haiku found **2** misnamed functions it can’t. Data names stay review. See “Names” |
|  | A name never mentions logging; a log-only function starts with `Log` | Review | Split | Arch test: every `[LoggerMessage]` method starts with `Log`, 119 of 119 do. “Never mentions” stays review: “Metrics” is a domain word here (`PublishMetrics`, `ToMetrics`) |
|  | A test’s name is a fact; a function’s test class is named after it | E2E only | Arch test | `Situation_Outcome` shape for every test (995, 0 hits). Nested test class names a member of the tested type: **2 hits**, `From` in `PostgresConnectionStringTests` and `RabbitMqConnectionStringTests`, whose function is `Of` |
| ✅ | A primitive with rules is a value object | Review | Split | Own analyzer for a primitive checked and rejected outside a value object: 0 real hits. A one-time list of primitive parameters on slice APIs: 2 candidates. See “Primitives” |
| ✅ | A value object checks only its own value; `Parse` has no effects | Review | Own analyzer | `Parse` takes one parameter (1 hit, not a violation) and calls only an allowed list (0 hits). See “Value-object parsing” |
|  | A value object is a sealed record, private constructor, no positional list | Review | Arch test | Reflection over `ValueObjects/`: 46 of 46 hold |
|  | A family member converts explicitly; code never takes the shared base | Review | Own analyzer | A parameter typed as an abstract value-object base. Not measured; low value |
| ✅ | Different data per case is a union | Review | **Decided (Joan, 28 Dec):** two own analyzers: the shape check (1a) and the reading check (3, counting only `Nullable<T>.Value`, `!`, `OrThrow()` and throwing `Match` arms) | Shape: 3 hits, at most 1 real (`ReadRam`). Reading: 0 hits. See “Unions instead of flags” |
|  | A type nests only when private | Review | Own analyzer | Non-private nested types other than union cases and test classes per function: 0 hits |
|  | A pure function is static in a static class | Review | Own analyzer | A proven-pure method in a non-static class: 20 real hits in production (19 private helpers in shell classes), 43 in tests. CA1822 alone isn’t precise. See “Pure functions in a static class” |
|  | It reads only its parameters | Clock: build | Split | Add: no AsyncLocal, [ThreadStatic] or static mutable field. 0 hits |
|  | It acts only through its return value | Review | Review |  |
|  | Every outcome is in the return type | Review | Split | Own analyzer: no `out` parameter declared (calls to `TryParse` stay). 0 hits. `Option` vs `T?` stays review |
|  | No `bool` or enum parameter that switches the body | Review | Review | Scan: 8 `bool` parameters, all data (`steady`, `runWslExists`), none a switch |
|  | Behaviour passed in is a function | Review | Arch test | Every interface has two or more implementations: 1 interface, 2 implementations |
|  | Collections are transformed, not looped over | Review | Review | 40 loops in production, nearly all the shell loops project-rules.md allows |
|  | A union is matched with `Match` or `Handle` | Review | Own analyzer, after decision 1 | 0 `switch` on a union; **13** `is Union.Case` patterns (see the proposals) |
|  | `Match` when branches return, `Handle` when they act | Compiler | Compiler | Dunet’s void `Match` counts as `Handle`; nothing to add |
|  | Gather, decide and act never share a line | PT0001, nested calls | Own analyzer | Extend PT0001: no `Match` or `Handle` on a call’s result (`Decide(…).Handle(…)`). 0 hits |
|  | Expected failures returned, unexpected thrown | Review | Review |  |
|  | `Result`s are composed, not checked | Compiler | Compiler | `IsSuccess` is internal to Functional |
|  | No type pattern on one case of a `Result` or `Option` | Review | Own analyzer | 1 hit, the documented `yield return` exception, which the analyzer allows: 0 findings |
|  | Independent validation errors are accumulated | Review | Review |  |
|  | One sandwich per unit of work; the framework shapes entry points; where shell code lives | Review | Review |  |
|  | No interface for a single implementation | Review | Arch test | Same check as “behaviour passed in” |
|  | A decision returns an action union; FSM; long-running loop | Review | Review |  |
|  | A context object is never static, ambient or AsyncLocal | Review | Own analyzer | Same check as “reads only its parameters” |
|  | Every log event has its own function, private or in `<Class>Logs` | Review | Arch test | No direct `logger.LogX(…)` call (0), and the 5/6 split below. 0 hits |
|  | A log function has one caller; no two share a text | Text: build | Arch test | One caller, by Roslyn references: 119 functions, 0 hits. A text scan gave 6 false alarms (action cases with the same name), so it must be semantic |
|  | Log each case where handled; log an exception once | Review | Review |  |
|  | The level follows the result | Review | Review |  |
|  | A log line is an event with fields, constant text | Compiler | Compiler | `[LoggerMessage]` needs a constant; field names and units stay review |
|  | Logging is synchronous, to console or file | Review | Review | One place, `CommandHost` |
|  | Output for the user is not a log line | Review | Review | Scan: `Console` appears only in the CLI |
|  | Log lines are never tested; an audit trail is not a log line | Review | Review |  |
|  | The 10 judgement calls (one name per concept, one reason to change, sharing, hard to misuse, …) | Review | Review |  |

## Architecture (architecture.md)

Architecture is where checks fit best: 9 of its 23 rules are checked today, 9 more can be, and 5 stay review only. Every proposed check here flags nothing today, so they guard what the 25 December pass fixed.

| Decided | Rule | Today | Strongest | Check and hits today |
| --- | --- | --- | --- | --- |
|  | A slice is a project; it owns its types and API | Review | Review |  |
|  | Data-collection slices never reference each other | Build | Arch test | `SliceReferences` |
|  | Setup and Reporting reference no slice | Build | Arch test | `SliceReferences` |
|  | Orchestration composes; Reporting computes the ranked figures once | Review | Review |  |
|  | The CLI sees only Functional, Infrastructure, Orchestration, Reporting | Build | Arch test | `SliceReferences`, transitive too |
|  | A new project or reference updates `SliceReferences.Allowed` | Build | Arch test |  |
|  | A slice’s boundary is its public concrete classes or static methods | Review | Split | Arch test: in a slice, public types sit only at the root or in `ValueObjects/`. 0 hits (Infrastructure, the kernel, keeps 9 public types in its folders by design and is left out). “One per job” stays review |
|  | The Orchestrator is a use case | Review | Review |  |
|  | Every type is shell, pure code or data; pure classes carry no suffix | Review | Split | Arch test: no type name ends in `Helper(s)`, `Util(s)`, `Utilities`, `Manager`, `Service`, `Module`, `Common`. 0 hits. Open question: Functional’s 14 `…Extensions` classes (see decision 5) |
|  | An interface only with several implementations; no named delegate at the boundary | Review | Arch test | Each interface has 2+ implementations; no `delegate` type. 0 hits |
|  | `Recording<T>` is never registered in DI | Review | Arch test | No `Recording<` in a `ServiceCollectionExtensions`. 0 hits |
|  | Dependencies are never bundled; `IServiceProvider` only in the composition root | Review | Split | Arch test: `IServiceProvider` and `GetRequiredService` only in `ServiceCollectionExtensions` and `CommandHost` (19 uses, all there), no type named `…Dependencies`. “No records of functions” stays review: the one record holding a `Func`, `Column.Plain`, holds a pure projection, which is fine |
|  | No partial application to wire dependencies | Review | Review | What a lambda captures needs judgement |
|  | No “Module” | Review | Arch test | Folded into the suffix check. `MemoryModule` (a RAM stick) is a domain word, so the check reads the suffix of static classes, not any mention |
|  | One type per file, named after it | Build | Existing analyzer | SA1402, SA1649, PT0002 |
|  | No grab-bag files | Review | Arch test | No file named `Api`, `Types`, `Models`, `Delegates`, `Helpers`, `Utils`, `Common`, `Constants`. 0 hits |
|  | The project root holds the public API | Review | Arch test | Same check as the boundary. The 6 internal `…Logs` classes at the roots are the logging rule’s siblings, a named exception |
|  | Everything else is in a concept folder; `ValueObjects/` is the one role folder | Review | Arch test | No folder named `Internal`, `Api`, `Models`, `Helpers`, `Utils`, `Common`, `Types`. 0 hits in 42 folder names |
|  | A value object used by several slices lives in Infrastructure | Review | Compiler (half) | Slices can’t see each other, so the compiler already stops sharing a slice’s value object. Moving one that only one slice uses stays review |
|  | A folder is a namespace | Build | Existing analyzer | IDE0130 |
|  | Tests mirror the folders | Build | Arch test | `TestFolders` |
|  | Projects set no warning property | Build | Arch test | `WarningSettings` |
|  | The run is a forward-only railway; Teardown in a `finally` | Review | Review |  |

## Project rules (project-rules.md)

The formatting and argument rules are already checked. The new checks here are mostly existing .NET analyzers and the documentation contract, and they are where today’s findings are.

| Decided | Rule | Today | Strongest | Check and hits today |
| --- | --- | --- | --- | --- |
|  | Absence is `Option<T>`; `T?` only at framework boundaries | Review | Split | Arch test: no `T?` in a public signature of a data-collection slice or Setup, except `K6OutputLines`’ two, which the rule names. 0 other hits. Reporting’s plain numbers stay out of scope |
|  | E2E scenarios may wrap several arguments on one line | Config | Config | PT0003 off in `Scenarios/` |
|  | Two `InternalsVisibleTo` grants go to component-test projects | Review | Arch test | Grants only to the slice’s own `.Tests`, plus the two named. 14 grants, 0 hits |
|  | Analyzers follow Roslyn’s conventions | n/a | n/a |  |
|  | Orchestration may repeat; elsewhere, share what changes together | Review | Review | See “Duplication” in the proposals |
|  | A helper that logs and returns is named after the outcome | Review | Review |  |
|  | A `[GeneratedRegex]` method is named after what it matches | Review | Review |  |
|  | A phase is `Run` and its name | Review | Review |  |
|  | A long-running loop is a Stateful Shell; the shell has no `if` on what it observed | Review | Review |  |
|  | “The first one that works” is a lazy async query | Review | Review |  |
|  | A loop inside one call stays a plain loop | Review | Review |  |
|  | `Result` and `Option` come from Functional; `IsSuccess` is internal | Compiler | Compiler | Optional arch test: no other functional package. 0 hits |
|  | `Map`/`Bind` are `Select`/`SelectMany` | Review | Review |  |
|  | A side effect on one case is `Tap`, not a `Match` with an empty arm | Review | Own analyzer | **1 hit**: `ProcessMonitoringAssertions.cs:146` (`failure: _ => { }`) |
|  | `using static` shortens construction | Review | Review |  |
|  | Every primitive with a rule is a value object | Review | Review |  |
|  | A slice’s public records hold value objects | Review | Review | Which number has a rule is judgement |
|  | No back doors: `Parse(…).OrThrow()` has a comment saying why | Review | Arch test, if the rule says where the comment goes | 38 calls; **2** with no comment in the 4 lines above: `PerformanceTester.SystemMonitoring/Sampling/Sampler.cs:47`, `PerformanceTester.ApiLoadTesting/Summary/LoadTestSummary.cs:62` |
|  | A pure function that builds a value object may be a static method on it | Review | Review |  |
|  | `ToString()` returns the underlying value | Review | Arch test | Part of the value-object shape test. 0 hits |
|  | A family’s base is `abstract` with a `protected` constructor | Review | Arch test | Part of the value-object shape test. 0 hits |
|  | Don’t null-check what DI provides | Review | Own analyzer | No ThrowIfNull or ArgumentNullException in a constructor. 0 hits. CA1062, which asks for the opposite, stays off |
|  | Return early with guard clauses | Review | Review |  |
|  | Cancellation: a long-running loop ends normally, one-shot work throws | Review | Review |  |
|  | A loop wraps each framework wait once | Review | Review |  |
|  | Only the CLI catches the run’s `OperationCanceledException` | Review | Review | 3 other catches, all right (the Orchestrator logs and rethrows, `ContainerMonitor` ends its loop, `ApiWarmup` catches an HTTP timeout): a check would need 3 exceptions |
|  | No catch-all | Review | Existing analyzer | CA1031. **10 hits**, all in test and test-helper code: `IntegrationTesting` (4), `OrchestratorProcessDeathTests` (4), Reporting’s `FileSystem` (2). It lets every `when` filter through, so production is clean |
|  | Up to 5 log functions in the class, 6+ in `<Class>Logs.cs` | Review | Arch test | 119 functions in 20 files, 0 hits |
|  | A value object field logs its `ToString()`; failures logged by `LogRunFailed`; the log file adds run and phase | Review | Review |  |
|  | Arguments: no construction, call or changing value as an argument | Build | Own analyzer | PT0001 |
|  | A named value sits right above the line that uses it | Review | Own analyzer, later | Possible (a local whose one use isn’t the next statement), not measured. Worth trying only after the rest |
|  | A member that only names a value sits above its user; a breaking match arm becomes a method | Review | Review |  |
|  | Formatting: braces, blank lines, wrapping, `dotnet format` | Build | Existing and own analyzers | IDE2000, IDE2003, PT0003, CI |
|  | Measurements read one clock | Build | Arch test | `WallClockReads` |
|  | Report file names and `test_date` are UTC | Review | Review |  |
|  | Text for people and files uses `InvariantCulture` | Review | Existing analyzer | CA1304, CA1305, CA1310, CA1311. **11 hits**, all in test code: `int.ToString()` in `BaseE2E` (3), `Convert.ToInt32` in `PostgreSQL`, `StartsWith`/`EndsWith(string)` in 7 assertions. CA1307 is not recommended: 106 hits that ask for `StringComparison` where the default is already ordinal |
|  | Text from outside is cleaned once with `ControlCharacters.Clean` | Review | Review |  |
|  | Public members of data-collection slices, Setup and Infrastructure have XML docs | Build | Compiler | CS1591 |
|  | The ten slices have a README and a `how-it-works.html` | Review | Arch test | 0 hits |
|  | A README is a contract: Usage, Structure with one row per folder | Review | Arch test | Every folder has its own row and every row is a folder: **3 hits**, rows that group folders (`Progress/, Screen/` in Cli; `Cpu/, Warnings/, Progress/, Results/` in Orchestration; `Linux/, Windows/` in SystemMonitoring) |
|  | Each file’s role is in its XML `<summary>` | Review | Arch test | **2 hits** in production: Reporting’s `FolderPath` and `ResultsOutputFolder`. 133 of 297 test files have none (decision 2) |
|  | A change updates its README and page in the same PR | Review | Review |  |

## Tests (testing-rules.md and the E2E rules)

The E2E shape rules are already checked by `ScenarioShapeTests`; the proposals bring the same kind of check to the other test levels. The scope rule, the heart of both files, stays review only.

| Decided | Rule | Today | Strongest | Check and hits today |
| --- | --- | --- | --- | --- |
|  | A function test has no fakes and no containers | Review | Arch test | A `.Tests` project references no Testcontainers, `IntegrationTesting` or fake (`IntegrationTesting.Tests`, which tests those helpers, is named). 0 hits |
|  | A component test goes through `AddXxx()`, against real containers, never a mock | Review | Split | Arch test: no mocking package (Moq, NSubstitute, FakeItEasy). 0 hits. “Through `AddXxx()`” stays review |
|  | A test’s scope is everything the code did; a tolerance only with a comment | Review | Review |  |
|  | Test every behaviour; a flaky test is fixed, never retried | Review | Split | Arch test: no retry package or attribute. 0 hits |
|  | A trivial value object has no test | Review | Review |  |
|  | CI runs the tester against the Go service | CI | CI |  |
|  | Test code follows the production rules | Build | Build | The analyzers run in test projects |
|  | A test-data class is `<Type>Builder` | Review | Review |  |
|  | `Situation_Outcome`; a function test in a class named after the function | E2E only | Arch test | Same check as the baseline row: 0 shape hits in 995 tests, **2** nested classes named `From` |
|  | A test class is named after its type, in the mirrored folder | Build | Arch test | `TestFolders` |
|  | Component and product assertions are `AssertingThat` extensions; no FluentAssertions | Review | Split | Arch test: no `Assert.` in an `IntegrationTests` test class outside `Infrastructure/`, and no FluentAssertions. 0 hits. IDE0060 adds the half that matters: **4** assertion extensions never use the object under test (`GoldenFileAssertions` 2, `ReportingAssertions` 2), so they assert on something else |
|  | Progress is observed through `ProgressRecorder<T>`, no hand-written locks or waiters | Review | Arch test | No `TaskCompletionSource` or `lock` in an `IntegrationTests` project. 0 hits. The E2E `CliRun` uses both to wait for terminal lines, which is not a slice’s progress (decision 4) |
|  | Wait conditions are pure queries in a static class | Review | Review |  |
|  | Culture is checked with `Cultures.Under` | Review | Arch test | `CultureInfo.CurrentCulture` is set only in `PerformanceTester.Testing/Cultures.cs`. 0 hits |
|  | A test helper is `async` only when it does I/O | Partly | Compiler | CS1998 already flags `async` without `await` |
|  | `InternalsVisibleTo` only to the slice’s own function tests | Review | Arch test | Same check as project-rules.md. 0 hits |
|  | A test project never references another test project | Build | Arch test | `TestProjectReferences` |
|  | Isolation: own queue, vhost or table; no clean start assumed | Review | Review |  |
|  | Tests run one at a time (`maxParallelThreads` 1) | Review | Arch test | 11 of 11 integration and E2E projects set it; the 9 function-test projects have no file, so the rule should say “each integration test project” |
|  | `KnownLoad` tests carry the trait | Review | Review |  |
|  | Golden files are written again and compared whole | Tests | Tests |  |
|  | E2E scope: everything the CLI did; the run’s whole output is checked | Review | Review |  |
|  | E2E test shape (rule a, g) | Build | Arch test | `ScenarioShapeTests` |
|  | E2E strings only for text the CLI composes | Review | Review |  |
|  | BaseE2E owns everything that isn’t the scenario (rule b) | Review | Review |  |
|  | Terminal: act and wait are `Async`; `Read()` is not (rule c) | Review | Arch test | Reflection over `Infrastructure/Shell/`: 0 hits |
|  | Each snapshot has its `<Type>Assertions` next to it (rule d) | Review | Arch test | 5 of 5 |
|  | Assertion names and messages in the CLI’s words | Review | Review |  |
|  | Each vocabulary union has an `Unlisted` case, one file each (rule e) | Review | Arch test | 6 of 6 unions (`Duration` is a static class by the rule) |
|  | A case is added when a scenario needs it | Review | Review |  |

**CLAUDE.md.** Its rules that touch the tester are about shipping, not code: branch names after the change, PRs against `main`, rebase rather than merge, stacked PRs, watching a PR to the end. The one a machine can hold is the branch name: a PreToolUse hook on `git push` that refuses a generic name such as `claude/project-thread-…`. The comparability rule is about the services, outside the tester’s code.

## Proposed checks

Three packages, cheapest first. Together they flag **37 places** today: 29 in test and test-helper code, 5 in production code and 3 in READMEs. Where the compiled assembly shows a rule (visibility, setters, fields, parameters), a reflection test is cheaper to write and keep than an analyzer, so analyzers are kept for rules about how a line is written.

| Package | Checks | Hits today | Cost |
| --- | --- | --- | --- |
| 1. Existing analyzers | CA1031 (no catch-all); CA1304, CA1305, CA1310, CA1311 (culture); IDE0060 (unused parameter) | 27: catch-alls 10, culture 11, unused parameters 6 (one in production: `state` in `ConnectionDecisions.cs:28`) | Config lines, plus the fixes |
| 2. Architecture tests | Placement and names (public types at the root or `ValueObjects/`; no role suffix, file or folder; no `…Dependencies`). Wiring (interfaces with 2+ implementations, no `delegate`, `IServiceProvider` only in the composition root, no `Recording<T>` in DI, `InternalsVisibleTo` grants). Value-object shape (sealed or abstract, private or protected constructor, no positional list, `Parse` returns `Result`, `ToString`). Immutability (no setter, no mutable collection property, no `out` parameter, no static mutable field, no AsyncLocal). Nested types private. Test levels (function tests without containers or fakes; no mock, FluentAssertions or retry package; no `Assert.` in component test classes; no `lock` or `TaskCompletionSource` in integration tests; `CurrentCulture` set only by `Cultures`; `maxParallelThreads`). Test names for every test, and nested test classes named after a member. Logging, frozen as it is (`Log` prefix, the 5/6 split, no direct `logger.LogX`, one caller each). The docs contract (README and page per slice, one Structure row per folder, a `<summary>` on every production type). E2E infrastructure (`Async` names, snapshot assertions, `Unlisted`). `T?` in public signatures | 9: 2 test classes named `From`, 3 grouped README rows, 2 types without a `<summary>`, 2 `OrThrow` without a comment (if decision 6) | About 20 small tests in the existing project; the one-caller check needs Roslyn’s workspace |
| 3. Own analyzers | No type pattern on a `Result` or `Option` case, except around `yield return`. A union matched with `Match` or `Handle` (after decision 1). No `Match` or `Handle` on a call’s result, as an extension of PT0001. No empty `Match` arm: use `Tap` | 1 now (the empty arm), 6 more after decision 1 | Two or three analyzers with their test cases |

### Union matching

The 13 `is Union.Case` patterns fall into four groups. 6 are loop conditions in the Stateful Shells (`while (step is SamplerStep.KeepSampling keepSampling)` in the three monitors, `ConsumerConnection`, the `Orchestrator` and one test helper). 4 are an `if`/`else` chain in `PerformanceTester.Orchestration/Run/MonitorStops.cs` whose missing `else` means “any other progress: no change”. 2 are yes/no questions (`column is Column.Ranked` in `MarkdownTable`, `Outcome is ApiLoadTestOutcome.Aborted` in `TestReportContent`). 1 is in a test’s assertion. The rules don’t say which of these are allowed, so the analyzer waits for decision 1.

### Data and behaviour apart

Joan answered decisions 8 to 10: always no. Behaviour on data becomes an **extension member** in a static class next to it, as Zoran Horvat does (his `conf-2025-11-sinergija` and `immutable-domain-tools` repositories put C# 14 extension blocks on data-only records, in static classes named after the behaviour: AddressManagement, MoneyArithmetic, `Format`). His InvoiceLine still keeps a computed LineTotal, so this rule is stricter than his code.

**It works in the tester today.** It builds on .NET 11 with the default language version (C# 15): I compiled an extension block that gives a record methods, static members and operators, with warnings as errors. The analyzer can tell the two apart exactly. Roslyn 5.3, which the analyzers already use, has a node of its own for an extension block, so a member declared inside a record is never confused with one declared in an extension.

**Extension methods, never extension properties (Joan, 28 Dec).** C# 14 also allows extension properties, but they only save the `()`, and they hide what the rule wants visible. Joan’s reason: with the rule that data is not behaviour, `platform.IsWsl2()` tells a reader at a glance that this is behaviour, outside the record. `platform.IsWsl2` as a property could be part of the record or not, and the reader can’t tell without looking. So parentheses always mean behaviour, and no parentheses always mean data on the record. The community’s uses of extension properties don’t fit here either: they are mostly for types you don’t own (`list.IsEmpty` instead of `!list.Any()`), or to make a GetX() look like a field, and we own every record ([Microsoft](https://devblogs.microsoft.com/dotnet/csharp-exploring-extension-members/)). The cost: every calculated property that moves out becomes a method, its call sites gain `()`, and a noun name gets a verb (`Rate` becomes CalculateRate(), `ReadCall` becomes BuildReadCall()).

**The rule:**

- **A record, a union or a value object declares only data:** positional and `{ get; init; }` properties, named constants, constructors, and overrides of `ToString`, `Equals`, GetHashCode.
- **Its only members with code are the ones that need its private constructor:** `Parse` and its private helpers, and factories such as `Of` (an extension can’t reach a private constructor).
- **Everything else is an extension method** in a static class named after what it does: what were computed properties, instance and static methods, conversions, operators. **Never an extension property:** the analyzer flags one too.
- **Named exceptions:** `Next()` stays on its own type (Joan’s earlier decision); `CompareTo` stays where it implements `IComparable<T>`; a family’s protected `Shown` stays, because it feeds the base’s sealed `ToString` override and an extension can’t take part in an override; Functional’s `Result` internals stay only if Joan keeps them as kernel code (they could become internal extension methods too).
- **A static class** holds functions and named constants, never a mutable field (0 hits). **A non-static class is a shell** and is flagged only when it has no instance field and no base type.

**What it flags today: 29 types, about 80 members.**

| Kind | Types | Members to move | Verdict |
| --- | --- | --- | --- |
| Records | 18 | 28 computed properties (`RunMetrics` 16), 14 methods (`EventTracking.Decide` and 4 helpers, `ManagementApi`’s 3 `Build…Url`, `LegacyThroughputSample`’s 2 `To…`, `With`, `SelectContainer`, `Close`), 7 static methods (`Start`, `StartAt`, `FromKilobytes`, `WarmupCost.Calculate`, `RunMetrics.CalculateErrorPercent`, 2 helpers) | All move. `TargetSignal` becomes a shell class: it holds a `TaskCompletionSource` |
| Unions | 5 | `Describe` (3), `LoadRequest`’s 2 properties, `ListeningProcessQuery`’s parsing (about 8 members), `Result`’s 4 internal properties | All move, `Result` by Joan’s choice |
| Value objects | 5 | `NonNegative`’s 12 comparison operators, `RabbitMqConnectionString.ToUri`, `PostgresConnectionString.SwitchDatabase`, 2 `ToContainerName` | All move |
| Classes | 1 | `CommandRunner` holds nothing | Becomes static |

What stays on value objects: 4 `Next()`, 1 `CompareTo`, 4 `Shown`, the `Parse`, `Of`, `FromCommandLine` and `ParseBytes` that call the private constructor, and the `ToString` overrides.

Shell classes keep their state: 6 hold mutable fields on purpose (`LineBuffer`, `ConsoleScreen`, `LogWriteFailures`, `Deliveries`, `MonitorRecordings`, `PowerShellSession`), as the baseline allows. The pinned baseline says a pure function may be “a method on an immutable record”, so this rule is a project exception to the baseline, or a Playbook change; where it lives is not decided yet. Test code was not scanned: xUnit shapes test classes.

### More structural checks in review-only rules

A second sweep of the review-only rules for a part the build can hold:

| Rule | Structural part | Hits today |
| --- | --- | --- |
| A phase is `Run` and its name; a part gets its own verb | Arch test: the Orchestrator’s `Run…Async` methods are `RunAsync` or `Run` + a `TestPhase` | **1**: `RunInBatchesAsync`, a part of the warmup |
| `Parse` has no effects | Own analyzer on what `Parse` calls (see “Value-object parsing”); a check on usings can’t see it, because production projects use implicit usings | 0 |
| The Stateful Shell has no `if` on what it observed | Own analyzer: no `if` or `switch` inside the `while (step is …)` loop | 0 `if`; 1 ternary in `ConsumerConnection` on the timer’s task, which is plumbing |
| A test-data class is `<Type>Builder` | Arch test: a test class with `Build()` ends in `Builder` | 0 |
| `Map`/`Bind` are `Select`/`SelectMany` | Arch test: Functional declares no `Map` or `Bind` | 0; low value |
| `KnownLoad` tests carry the trait | Arch test: a test that burns a known CPU load has the trait | Possible, not measured per test |

Tried and rejected: a verb check on `[GeneratedRegex]` names (it would flag `Runs` and `Round`, both nouns here), on `bool` parameters, and on loops in pure code.

### Pure functions in a static class

**The check, tried as a throwaway analyzer.** It flags a method in a non-static class that uses no instance state and is proven pure: every call is on the allowed list (the `Parse` list plus LINQ, collections, `Math`, `string`, `TimeSpan`, formatting, Regex, Functional, our records’ constructors and properties, Dunet’s `Match`) or goes to another method proven pure. An unknown call means “not proven”, so it isn’t flagged. Calling an `Action` counts as an effect. Records and value objects are left to the data-and-behaviour analyzer, which already flags them; it flags none of the hits below.

**Production: 22 hits, 20 real under the strict rule,** in 9 shell classes:

- `Orchestrator`: 7 (`ToPhaseCompleted`, `ToWarmupCompleted`, `ToEventTestCompleted`, `ToApiTestEnded`, `ToApiTestCompleted`, `DescribeWarmupStart`, `FormatAmount`)
- `ServiceDiscovery`: 3 (`FailNoProcessFound`, `FailNotFound`, `IsFound`). `ApiLoadTester`: 2 (`ToFound`, `FailNotFound`). `SystemMonitor`: 2 (`ToRead` twice)
- One each: `DatabaseCleaner.IsRetried`, `DockerMonitor.CheckAllSampled`, `DockerStatsClient.IsDockerUnreachable` (public), `LinuxMachineDetector.ReadOnHost`, `MonitorStops.ToContainerKey`, `K6OutputLines`’ `LineBuffer.Decode`
- **Not real:** `Orchestrator.ReportApiProgress` passes its `Action` to `Tap`, an effect the check missed; counting an `Action` passed on as an effect fixes it. `PartialTypeFileNameAnalyzer.IsCompilationUnitOrNamespace` falls under the Roslyn exception. Neither counts.

19 of the 20 are private helpers, so under the strict rule they move to a static class next to the shell class (for example `Orchestrator`’s 7 to one class of phase messages). Three of them, as written today:

```csharp
// Orchestrator
private static TestRunProgress ToPhaseCompleted(TestPhase phase, string message) => new TestRunProgress.PhaseCompleted(phase, message);

// ServiceDiscovery
private static bool IsFound(Option<ProcessId> processId) => processId.Match(some => true, none => false);

// DatabaseCleaner
private static bool IsRetried(ClearDatabaseError error) =>
    error.Match(
        serverUnreachable => false,
        databaseNotFound => false,
        retriesExhausted => true);
```

**What the rule in the repo says.** The baseline reads “a pure function is `static`, in a `static class` that acts as a module, or a method on an immutable record”, and architecture.md adds that pure code is the `static` classes. So read literally, a private static helper in a shell class already breaks it, which is Joan’s strict reading. Two lines pull the other way: the baseline’s next sentence names only *instance* methods (“never an instance method on a class with mutable fields or injected services”), and project-rules.md makes these helpers on purpose (“a match arm that would break a rule becomes a small named method”, and outcome helpers such as `FailNotFound`). With the strict reading, those lines should say the named method goes to a static class.

**Tests: 43 more,** mostly private builders and readers in test classes (`SamplerTests.BuildStartFailed`, `WarmupBatcherTests.ReadAmount`, `MarkdownTableTests.ReadLastTwoCells`): 34 in function and component test classes, 7 in the E2E infrastructure and 2 in IntegrationTesting. One of the 2 is `ContainerManager.Instance`, a lazy singleton, which is a false alarm. Test code follows the production rules, so strict means moving them too. A named exception for private helpers in a test class would keep the check at 0 there.

**Misses:** a pure method that calls something not on the list, such as a method of another project’s class, isn’t flagged. The check stays quiet there by design, so it misses some and raises no false alarms.

**Precision:** 1 false alarm today, fixed in the check, and 1 named exception (the analyzers). It meets the bar.

### Names

I collected every name in production code with Roslyn: 670 distinct function names and 2,014 distinct data names (types, properties, fields, parameters, locals, enum members).

**Functions, by a verb list.** The 670 names start with 134 distinct first words. Every one is a verb or an allowed form (`To`, `From`, `Of`, `Is`, `Has`, `Can`, `Next`, `OrThrow`, `ValueOr`, `With`, `Tap`, `Map`, `Bind`, `Main`, `On…` for an event handler). An analyzer that checks the first word against that list, kept in the repository, flags **0** today and stops any new first word until someone adds it. It has two blind spots. About 15 first words are both noun and verb (`Count`, `List`, `Report`, `Record`, `Sample`, `Stream`, `Round`, `Step`), so it can’t tell `Count()` the noun from the verb. And it passes a noun phrase whose first word happens to be a verb.

**Functions, by Haiku.** I gave the list to a Haiku model twice, with the rule and its allowed forms, and asked which names don’t start with a verb.

| Run | Flagged | Real | False alarms |
| --- | --- | --- | --- |
| 1 | 11 | 2 | 9: `Color` (a verb), `OnMessageReceivedAsync`, and 7 allowed names (`Main`, `OrThrow`, `ValueOr`, `ValueOrUndetected`, `With`, `WithRate`, `Transition`) |
| 2 | 4 | 2 | 2: `Color`, `OnMessageReceivedAsync` |

Both runs found the same 2 real ones, which the verb list misses because “Abort” is a verb: `AbortReason` in `PerformanceTester.ApiLoadTesting/K6/K6Exit.cs` and `AbortReasons` in `PerformanceTester.Reporting/Comparisons/ComparisonMarkdown.cs`, both nouns. The false alarms ranged from 2 to 9 between runs.

**Data names, by Haiku.** Asked which names read as an action, run 1 flagged 90 and run 2 flagged 75, with 62 in both (93 in all). Nearly all are right by the rules:

- About 35 are action-union cases, which the rules name as commands: `KeepSampling`, `LogReadFailed`, `ShowProgress`, `GetNetTcpConnection`.
- About 25 hold a function, so the baseline wants a verb: `parse`, `bind`, `reportProgress`, `signalFirstSample`.
- About 20 are `Is`/`Has`/`Was` booleans: `IsRanked`, `hasNext`, `WasAborted`.
- The rest are past tenses or noun phrases: `took`, `ran`, `PublishMetrics`, `LogWriteFailures`, and constants named after the command they hold (`ListTables`, `ClearLine`).

At most 3 are worth a look: the private type `ReadRam` in `LinuxMachineDetector`, and the shell classes `Retry` and `PublishWhileTracking`, which architecture.md itself names. So a data-name check raises about 30 false alarms per real one, even before excluding the kinds above.

**Recommendation:** add the verb-list analyzer as a build check, and rename the 2 functions. Use Haiku only as a review aid on a PR’s new names, never as a gate: it catches what the list can’t, but its noise changes from run to run. Data names stay review only.

### Primitives

**Joan’s heuristic, a primitive checked before it is used.** A Roslyn scan of the 1,119 production methods for an `if`, `?:`, `switch` or `Ensure` comparing a primitive parameter (number, text, `TimeSpan`) with a constant flags 50 places. 21 are value objects’ own parsing. The other 29 are almost all right where they are: divide-by-zero guards (`total > 0`, `elapsed > TimeSpan.Zero`), formatting choices (`margin <= 0`), a classification (`DiskType.FromDeviceName` on a device name starting with `nvme`), and decisions on a count (`received >= Count`). Too noisy for the build.

**Checked, then rejected (decided by Joan, 28 Dec).** Only a check whose branch throws or returns a failure. Outside value objects, it flags **2**: `DurationText.Parse` and `K6Output.ParseLine`. Both parse text from outside, which is what a value object’s `Parse` does, so neither is a violation. With parsing functions exempt, it flags 0. It finds nothing today, but it would stop the pattern the rule forbids from creeping back, so it is worth the small analyzer.

**One-time list: primitive parameters on the slices’ public methods.** 9 methods. 2 are candidates for a value object: `ApiWarmup.CallAsync(int count)` and `ServiceDiscovery.FindProcessIdAsync(TimeSpan timeout)`. 3 are boundary parses (`ApiSettings.Parse`, `MonitoredContainers.Parse`) or union data (`ClearDatabaseError.RetriesExhausted`). 4 are `RunWarning` cases that carry text and numbers for the report, which stay primitive under the rule on Reporting’s plain numbers. This list goes into the closing pass, not the build.

### Value-object parsing

Both halves of “a value object checks only its own value; `Parse` has no effects” can be held by one analyzer. I scanned every `Parse`, `Of` and `FromCommandLine` in the 46 value objects, following the private helpers each one calls.

**`Parse` takes one parameter (Joan’s idea).** 46 of the 53 parsing methods take one. The other 7:

| Method | Parameters | Verdict |
| --- | --- | --- |
| The family helpers `Parse<T>` in `NonEmptyString`, `FolderPath`, `Url`, `NonNegative` | value, display name, factory | Exempt: the protected family helper project-rules.md describes |
| `RabbitMqConnectionString.Parse` | user, password, host, port, vhost | Not a violation: it builds the value from parts that are already value objects, and each part ends up in the URI. It should be named `Of`, as `PostgresConnectionString.Of` is |
| `PostgresConnectionString.Of`, `ServiceName.FromCommandLine` | 5 and 2 | Factories, not `Parse` |

So the rule “`Parse` is public, static and takes one parameter; the family’s protected `Parse<T>` is the exception” flags **1** today, and renaming it to `Of` fixes it. A refinement (several parameters only when each one is stored) would let it through instead; the rename is simpler and keeps the rule to one sentence. `IParsable` isn’t used anywhere, so it needs no exemption yet.

**No effects: a list of allowed usings won’t work.** Production projects turn on implicit usings, so `System.IO`, `System.Net.Http` and `System.Threading` are in scope in every file without a `using` line: a value object could call `File.Exists` and the list would never see it. `System` itself holds both `Math` and `Console`, and a fully qualified name skips usings altogether.

**No effects: a list of allowed calls works.** Everything the 53 methods and their helpers call, about 30 targets in all, fits a short list:

- text: `string` and `char` members (`Trim`, `IsNullOrWhiteSpace`, `Contains`, `StartsWith`, `Split`, `string.Create`), `ControlCharacters.Clean`, `CultureInfo.InvariantCulture`;
- numbers and time: `int.TryParse`, `Math.Round`, `TimeSpan.From…`, `TimeSpan.Zero`, `DurationText.Parse`;
- formats: `Uri.TryCreate`, `Uri.IsWellFormedUriString`, `Uri.EscapeDataString`, and `Path`’s name functions (`GetFileNameWithoutExtension`, `GetInvalidPathChars`), which only read the string;
- composition: LINQ, `Result` and `Option`, the type’s own constructor and helpers, another value object’s `Parse`;
- one named exception: `NpgsqlConnectionStringBuilder`, Npgsql’s own parser for its format.

No `Parse` reads a mutable static field, the clock, the environment, a file or the network: **0 hits**. The analyzer reads the semantic model, so implicit usings, aliases and fully qualified names all resolve to the same member, and it follows calls into the type’s own helpers. A new effect, say `File.Exists`, fails the build until someone moves the check to where the value is used.

### Unions instead of flags

**What the rule says.** “Cases with different data are a discriminated union: an `abstract record` parent, one `sealed record` per case, each with only its own fields. Never a status enum plus nullable fields. Constants without data stay an `enum`.” So a result that is either aborted (with a reason) or completed (with numbers) is two cases, not `WasAborted` plus a nullable `AbortReason`. In this project `Option<T>` counts as nullable.

I scanned the 157 records in production code (unions left out) for the three candidate checks.

| Check | Hits | Real | Why the rest are fine |
| --- | --- | --- | --- |
| 1a. Shape: a `bool` or enum next to an optional field | 7 | 0 to 1 | 4 are the report file’s types (`ApiResults`, `WarmupResults`, `SystemInfo`) or OS labels (`Machine`), both allowed to be primitive by project-rules.md. `Panel` (`HasTitle`, an optional right axis) and `TestOptionValues` (`--warmup-fixed` beside optional names) hold independent facts. The candidate is the private `ReadRam` in `LinuxMachineDetector`: its source is the Windows host only when the RAM is known, which a union would say |
| 1b. Shape: two or more optional fields | 19 more | 0 | Independent unknowns: `RunMetrics`’ unmeasured figures, margins too small to compute, optional container overrides, labels Windows didn’t report |
| 2. Creation: built in places with complementary fields empty | 1 | 0 | Each candidate record is built in one or two places, so there is nothing to compare; the one `None()` is an optional override |
| 3. Reading: a flag or null checked, then `!`, `.Value` or `OrThrow()` on another field | 3 | 0 | All three `!` are on System.CommandLine’s `GetValue`, which returns `T?` for an option with a default. `Option` has no `.Value` outside Functional, so the pattern can’t be written today |

**Check 3 (reading), tried as a throwaway analyzer.** It flags a forced read of one field (`x.B!`, `x.B.Value`, `x.B.OrThrow()`, a `Match` with a throwing arm) after a check on another field of the same object (`if`, early return, `?:`, `switch` on an enum, a property pattern, a `when`, or the flag saved in a local first), in the same member.

- **Wrong examples:** 14 of 14 flagged (every form above, the Option forms included, and a flag read through a method on the record, `i.IsDone() ? i.Note! : …`). **Right examples:** 0 of 6 flagged (no force, same field checked and read, Option matched, `!` with no check, a different object, a value object’s `.Value`).
- **Misses:** the check in another method (`Ready(i) ? i.Note! : …`), the check on a copy (`var c = i; if (c.Done) … i.Note!`), a cast `(int)i.Count`, and `i.Note ?? throw`. The last two can be added; the first two need data flow, which isn’t worth it.
- **The tester:** 5 hits, all false alarms: `Orchestrator.DescribeWarmupStart` (2) and `ConfigurationTable.FormatRows` (3) check `WarmupMode`, then read a value object’s `.Value` (`WarmupEventCount.Value`). Those counts are limits in both warmup modes, so it isn’t a union case either. A semantic version that counts only `Nullable<T>.Value`, `!`, `OrThrow()` and throwing arms drops all 5: **0 hits**. The 3 System.CommandLine `!` are not flagged, because nothing is checked before them (they belong to the null-forgiving check, not this one).
- **Over check 1:** check 1 finds the shape (a flag next to optional fields) in our records; check 3 finds the misuse wherever the data comes from, a library’s type or a record check 1 exempts, and in the Option form. It’s cheap next to 1a and has no false alarms once semantic. **Recommendation:** 1a plus a semantic check 3 (an own PT analyzer).

**The domain already follows the rule.** The case where it matters most, an aborted API test, is a union in its slice (`ApiLoadTestOutcome.Aborted`). It becomes `WasAborted` plus `AbortReason` only in Reporting’s `ApiResults`, because the report file is JSON with `null`s, which project-rules.md allows. `WarmupResults`’ `…Steady` flags are the same.

**A better signal I checked:** a `bool` named after a state (`WasAborted`, `IsSteady`) next to an optional named after the same word (`AbortReason`). Outside the report file it finds nothing.

**Recommendation:** check 1a only, as a small analyzer. It exempts Reporting’s report-file types and the OS-label records by namespace, as project-rules.md already does, and names `Panel` and `TestOptionValues` as independent facts. It flags `ReadRam` today, to turn into a union or name as well. Checks 1b, 2 and 3 raise only false alarms or can’t happen, so they’re left out.

### Duplication

**Direction, from Joan:** duplicate by default. Most reuse is poor coding, such as several handlers sharing one service that holds code for everything. Business logic must be centralized; plumbing need not be. The Orchestrator is shared because it is designed to be called from several places (the CLI today, a web front end later), not to save lines.

**Proposed wording (not yet confirmed by Joan):** Duplicate by default. Code with different triggers (another user action, event, handler or slice) stays separate, even when it is identical today, because it will change at different times. Share code only in two cases:

1. It is business logic. A business rule or calculation lives in one place, and every handler calls it. The plumbing around that call stays in each handler.
2. It is designed to be called from several places, because a requirement asks for it, not to save lines. Example: the Orchestrator.

Similar code is never a reason to share.

**Can the build flag identical code inside one slice?** Only weakly. A scan of production code for identical runs of lines (whitespace, braces and comments ignored) found:

- 8 or more identical lines: nothing, inside a project or across projects.
- 5 identical lines: 3 places inside a project. `LinuxMachineDetector` and `WindowsMachineDetector` repeat how a `Machine` is assembled and `ValueOrUndetected`: same trigger (the machine description changes), so a real candidate. Functional’s `Validation` repeats by arity, on purpose. The `Orchestrator` repeats, which project-rules.md allows. 4 more places cross projects, allowed by default.
- With names replaced too, 6 lines: 8 places inside a project, all in CLI configuration and table code or the `Orchestrator`.

The check is precise only at 8 lines or more, where it flags nothing. The duplication the trigger question cares about is usually one line, a formula, a format string or a constant, which a clone scan can’t tell from coincidence. **Recommendation:** no build check; the new wording replaces the sharing rule in the judgement calls. Under it, the machine detectors’ shared lines are plumbing in two implementations and can stay apart; the closing pass only checks they hold no business rule.

## Decisions, and what stays in review

Ten rules can be read two ways, and each check waits for its answer. The recommendation comes first in each row.

| # | Question | Recommendation | Effect |
| --- | --- | --- | --- |
| 1 | Where may `is Union.Case` stand? | Only as a Stateful Shell’s loop condition and in a test’s assertion | `MonitorStops` (4) and the 2 yes/no questions use `Match`; the analyzer is then precise |
| 2 | Does “each file’s role is in its `<summary>`” cover tests? | Production and test infrastructure, not test classes, which are named after what they test | 2 production fixes; test infrastructure not yet measured |
| 3 | May a README’s Structure row group folders? | No: one row per folder | 3 READMEs split their rows |
| 4 | “No hand-written locks or waiters”: for what? | For observing a slice’s progress only | The E2E `CliRun` keeps its lock |
| 5 | Do Functional’s `…Extensions` classes break “no suffix”? | Changed by decisions 8 to 10, not yet confirmed: extension classes are named after what they do (ResultLinq, OptionFallback), never `…Extensions`, except .NET’s `ServiceCollectionExtensions` | Functional’s 14 `…Extensions` classes are renamed; the suffix check forbids `Extensions` with that one exception |
| 6 | Where does the `OrThrow()` comment go? | On the line above, or the same line | 2 comments to add |
| 7 | The duplication wording | Duplicate by default; share only business logic and what a requirement designs for several callers (proposed wording above) | Goes into the judgement calls; no build check |
| 8 | May a decision be a method on the state record (`EventTracking.Decide`)? | **Answered by Joan: no.** `Decide` becomes an extension member, or a static `Decide` like `Sampler.Decide` | `EventTracking` and `Window` move their methods; project-rules.md drops the second form |
| 9 | May a record have a one-line derived property (`Rate`, `ReadCall`, `IsWsl2`)? | **Answered by Joan: no, not even on a value object.** It becomes an extension method, never an extension property: the parentheses show it is behaviour outside the record | 28 computed properties on records, 2 on unions, plus 16 value-object operations (see “Data and behaviour apart”) |
| 10 | May a union describe itself (`ClearDatabaseError.Describe`)? | **Answered by Joan: no.** An extension member next to the union | 2 unions |

**Stays review only (about 60 rows):** the judgement calls (one name per concept, one reason to change, sharing, hard to misuse, the compiler over conventions, error types, typestate, what to hide); naming beyond the mechanical prefixes; which primitive has a rule; data and behaviour apart; purity, sandwiches, action unions, state machines and the Stateful Shell’s shape; expected versus unexpected failures and validation; cancellation; where shell code lives and what a lambda captures; the logging events, levels and fields (frozen); the arguments’ placement rules; UTC names and cleaning outside text; READMEs kept current; and the test scope, isolation and what is worth a test. These are what the closing pass checks once, project by project.

The logging rules are listed above only so the checks can freeze them as they are; none is changed.
