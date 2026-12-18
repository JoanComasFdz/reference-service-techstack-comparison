# Functional architecture: from delegates and modules to shell and core

**Date:** 2026-12-16
**Status:** Decided. Steps 1–9 are done, and step 10's StyleCop part; the Arguments analyzer (the rest of step 10) waits for a decision.
**Baseline:** [coding-rules-csharp.md](../coding-guidelines/coding-rules-csharp.md) (copied from the [Coding Playbook](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/coding-rules-csharp.md)), with project rules in [project-rules.md](../coding-guidelines/project-rules.md).

## Why

Five slices (Infrastructure, EventPublishing, ProcessMonitoring, DockerMonitoring, Orchestration) replaced their interfaces with named delegates and moved their logic into `XxxModule` static classes. The other four (EventConsuming, SystemMonitoring, ApiLoadTesting, Reporting) still expose interfaces. The delegate style did not make the code more functional:

- **A delegate is a one-method interface.** `StartProcessMonitoringDelegate` is registered as `monitor.StartMonitoringAsync`, an instance method of a stateful singleton. The dependency is the same; only the syntax changed. Several delegates are declared twice, once per consumer (`ClearDatabaseDelegate`, `FindServiceProcessIdDelegate`, `PublishEventsDelegate`, `StartProcessMonitoringDelegate`, `StartDockerMonitoringDelegate`), and "go to implementation" no longer works.
- **A module is static, not pure.** `ProcessMonitorModule` reads `/proc`, calls `Process.GetProcessById`, logs, reads the clock and mutates its context. That is shell code moved into a static class.
- **The context record is the shell's fields, moved.** `MonitorContext` is a `record` with setters, a `ConcurrentBag` and `TaskCompletionSource`s, passed into the static module that mutates it.
- **`BuildDependencies` is ceremony.** `WarmupPhaseModule.BuildDependencies` returns its four arguments in a record. The phase factories resolve services from `IServiceProvider` (a service locator). `TestOrchestrationModule.BuildDependencies` builds three layers of closures to bind a `CancellationToken`.
- **Many types per file.** `ConnectionModule.cs` has about 14 types, `ReportingPhaseModule.cs` about 10, and each slice has an `Api.cs` grab bag.

The pure code is small: CPU calculation, `ProcessNameExtractor`, `TestReportBuilder`, `ConnectionModule.StateMachine.Transition`. Everything else is shell, and the shell is allowed to be ordinary object-oriented code.

## What others do

| Source | Position |
|---|---|
| Mark Seemann, [Partial application is dependency injection](https://blog.ploeh.dk/2017/01/30/partial-application-is-dependency-injection/) | A partially applied function compiles to a class with a constructor. Injected impure functions make everything impure. |
| Mark Seemann, [Dependency rejection](https://blog.ploeh.dk/2017/02/02/dependency-rejection/) | The fix is to turn dependencies into input values and return values. |
| Mark Seemann, [Pendulum swing: pure by default](https://blog.ploeh.dk/2021/03/15/pendulum-swing-pure-by-default/) | In C# he still uses interfaces and DI for real dependencies, and moves decisions into pure functions (the impureim sandwich). |
| Mark Seemann, [Delegates are anonymous interfaces](https://blog.ploeh.dk/2009/05/28/DelegatesAreAnonymousInterfaces/) | A `Func` is a one-method interface; a second method needs a real interface. |
| Scott Wlaschin, [Six approaches to dependency injection](https://fsharpforfunandprofit.com/posts/dependencies/) | Use dependency rejection wherever possible. A record of functions is an interface; hard-coding the database at the edge is fine. |
| Vladimir Khorikov, [Domain model purity vs completeness](https://enterprisecraftsmanship.com/posts/domain-model-purity-completeness/) | "Replacing it with a delegate won't help either." Purity comes from moving I/O to the edges. |
| Jimmy Bogard, [Vertical slice architecture](https://www.jimmybogard.com/vertical-slice-architecture/) | High coupling inside a slice, low between slices; layer abstractions melt away. |
| Coding Playbook, axioms [13](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-13-impureim.md), [26](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-26-session-context.md), [27](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-27-stateful-shell.md) | The shell is classes with constructor injection and state. A session context holds working memory, never dependencies. |

## Decisions

1. **A slice exposes a public concrete class**, owned by the slice and registered in DI (for example `ProcessMonitor` with `StartAsync` and `GetMetrics`). No named delegates at the slice boundary.
2. **Interfaces only where there are several implementations.** `ISystemInfoDetector` (Linux and Windows) stays. `IEventConsumer`, `IMetricsCollector`, `ISystemMonitor` and `IApiLoadTester` each have one implementation and go. Tests run against real dependencies, so nothing needs a seam for mocking.
3. **The shell is ordinary classes with constructor injection.** Entry points (`BackgroundService`s, CLI commands) gather, call pure code, and act. Their state is private fields. Dependencies are never bundled into records of functions or passed through a context object.
4. **Pure code lives in static classes named after what they hold**, with no suffix. Every method in them is pure.
5. **One type per file.** A Dunet union is one type: its cases are nested `partial record`s, so the whole union lives in one file named after it.
6. **No "Module".** The suffix, the concept and the term are gone from code and docs.
7. **A process that only moves forward is a `Result` railway, not a state machine.** The test run always goes Setup → Warmup → EventTest → ApiTest → Teardown → Reporting, and a failure leaves the run. It never goes back or retries, so it is composed with `Bind` (or a LINQ query, so later phases can see earlier outputs). A process that can go back (the Docker connection: Connected → Disconnected → Connecting) stays a state machine. See [project-rules.md](../coding-guidelines/project-rules.md#forward-only-processes).
8. **Absence stays `Option<T>`, not `T?`.** The baseline asks for `T?`, but C# has no built-in option type and `T?` behaves differently for reference and value types. `Option<T>` stays for now; `T?` only at framework boundaries. See [project-rules.md](../coding-guidelines/project-rules.md#absence).

## Target shape of a slice

Example for ProcessMonitoring:

```
PerformanceTester.ProcessMonitoring/
  ProcessMonitor.cs               // public shell: BackgroundService, private state, constructor-injected logger
  ProcessMetrics.cs               // record
  ProcessMonitorProgress.cs       // Dunet union, replaces the Phase enum + State enum + nullable fields
  CpuSample.cs                    // record: CPU time and timestamp
  CpuUsage.cs                     // static, pure: Calculate(previous, current, processorCount)
  ServiceName.cs                  // static, pure: FromCommandLine(baseName, arguments)
  ValueObjects/SampleCount.cs
  ServiceCollectionExtensions.cs
```

The clock and `Environment.ProcessorCount` are read in the shell and passed in.

Orchestration becomes one shell class that runs the phases as a railway. The phase classes, `SharedPhaseDelegates`, the `Dependencies` records, `BuildDependencies` and the 33 delegates go. Cleanup stays in a `finally`.

## Code that conflicts with the baseline

Found while writing this plan; each is fixed as part of the slice that contains it.

| Conflict | Where | Baseline rule |
|---|---|---|
| Value objects named `Create(...)` | 27 value objects | A value object has a `Parse` that returns a `Result` |
| `if (result.IsFailure) return ...` | 19 places in production code | `Result`s are composed, not checked |
| Status enum plus nullable fields | `ProcessMonitorPhaseInfo` and its siblings in other slices | Cases with different data are a discriminated union |
| Clock read inside data types | `ProcessMonitorPhaseInfo.Starting`, `TimestampOrNow` | A pure function reads only its parameters |
| Comments that cite old guideline numbers | 17 source files | Old guidelines are removed |

`PerformanceTester.Functional` is missing combinators the baseline relies on. It has `Select`/`SelectMany` (LINQ), `BindAsync`, `MapError`, `Tap`, `TapError` and `Ensure`, but no plain `Map` and `Bind`, no `Combine` for accumulating validation errors, and no async `SelectMany` over `Task<Result<T, E>>`. The last one is what lets the Orchestration railway read as a LINQ query.

## Pause: refine the pilot first

**Status: done.** All six rounds are settled; the migration resumes at step 3.

After the pilot merged (#10), a review raised six questions. Each one changes what a migrated slice looks like. Settling them now means every later slice is migrated once, straight to the final shape. The alternative was to migrate everything first and then apply each decision to every slice in turn ("waves"). That was rejected for two reasons: most slices are still in the old style, so each wave would rewrite code the migration replaces anyway, and every wave would reopen all nine projects.

How each round works:

1. **Analyse** the question against the [baseline](../coding-guidelines/coding-rules-csharp.md), the playbook axioms behind it and the current code.
2. **Discuss and decide.**
3. **One small PR** that records the decision in [project-rules.md](../coding-guidelines/project-rules.md) and applies it to ProcessMonitoring, its tests and its `how-it-works.html`. Where the question is about code that only exists in another slice (for example Orchestration's partial application), the decision is recorded as a rule and applied when that slice is migrated.

Rounds, in order (earlier answers shape later ones):

| Round | Question | Status |
|---|---|---|
| 1 | **The shell.** Does `ProcessMonitor` respect the sandwich, and are its try/catch blocks in the right place? | Done: the sampling loop is a state machine (pure `Sampler.Decide` returning actions), cancellation is a value, and only expected exceptions are caught. |
| 2 | **Shared state in tests.** Is `ProcessMonitorProgressAwaiter` (a lock, a list, a dictionary of waiters) acceptable under the playbook, and what replaces it if not? | Done: one channel-based `ProgressRecorder<T>` in `IntegrationTesting` replaces the per-slice awaiters; wait conditions are pure queries. ProcessMonitoring, DockerMonitoring and EventConsuming use it; Orchestration switches when it is migrated. |
| 3 | **File organisation.** One flat folder, or folders by role (for example the public types in one folder)? | Done: the root holds the public API; everything else lives in folders named after a concept (`Sampling/`, `Naming/`), each a namespace. Done before round 2. |
| 4 | **More value objects.** When does a primitive become a value object? Candidates in the pilot: processor count, sampling interval, CPU percentage, memory, thread count, service name. | Done: every primitive with a rule; `CpuPercent` and `MemoryMB` moved to `Infrastructure`; no `FromX` back doors (total operations, or `Parse(...).OrThrow()` where the source guarantees the rule); `Parse` for the pilot's value objects. |
| 5 | **No inline construction as an argument.** For example `reportProgress(new ProcessMonitorProgress.MonitoringRequested(processId))` becomes a named value first, then the call. | Done: no construction, nested construction, call result or inline collection as an argument, in code and tests; fluent chains, lambdas, simple expressions and returns are allowed. Enforced in review. |
| 6 | **Partial application** (split from round 1). With a proper sandwich, are `Dependencies` records, `BuildDependencies` and lambdas that bind the `CancellationToken` still needed? ProcessMonitoring has none left, so this is decided as a rule and applied when the slices that have it are migrated (DockerMonitoring, Infrastructure, EventPublishing, Orchestration). It must be decided before step 3 resumes. | Done: no stored function captures a dependency, state, per-run configuration or a token. Dependencies become constructor parameters of shell classes; per-call values are parameters. Lambdas used within one call stay. Applied by steps 3, 4, 6 and 8. |

The pilot is now the template, and the migration order below resumed at step 3.

## Migration order

Each step is its own PR, with the build at zero warnings and all tests green. Each slice step also adds the slice's `how-it-works.html` (see [project-rules.md](../coding-guidelines/project-rules.md#documentation)).

1. **Docs.** Adopt the baseline, write the project rules, remove the delegate and module guidelines, fix `CLAUDE.md`. Done (#9).
2. **ProcessMonitoring (pilot).** Done, including the first `how-it-works.html`. About 820 lines; consumed only by Orchestration and its own tests. Proves the slice shape.
3. **DockerMonitoring.** Done. Same shell/core split as the pilot: `DockerMonitor` runs one `ContainerMonitor` per container, a loop around the pure `ConnectionDecider` (one observation union per state, so the random jitter is drawn in the shell and passed in). `DockerStatsModule.Dependencies` became the `DockerStatsClient` class. The integration tests use `ProgressRecorder<T>`; the pure functions have unit tests in `PerformanceTester.DockerMonitoring.Tests`.
4. **Infrastructure and EventPublishing.** Done. Replaced the boundary delegates with concrete classes. EventPublishing: `PublisherOperations.Dependencies` (closures sharing a mutable `PublisherContext`) became the `EventPublisher` class, with the connection as a private field; connect and publish return a `Result` for the failures the broker reports; the event builder takes the random picks, the ID and the clock as inputs, so it is pure and unit-tested. Infrastructure: the three DI lambdas became `ServiceDiscovery`, `DatabaseCleaner` and `QueueCleaner`; the commands that find a port's process, the `TRUNCATE` statement and the Management API settings are pure; `Poll` became `Retry`, shared by the process search and the database retry; `ProcessId.FromInt`, `Port.FromInt` and `DatabaseName.FromString` are gone.
5. **EventConsuming, SystemMonitoring, ApiLoadTesting.** Replace the single-implementation interfaces with concrete classes. EventConsuming is done: `IEventConsumer`/`IMetricsCollector` (two hosted services joined by a channel) became one `EventConsumer`; the tracking session and the throughput window are pure records, moved on under a lock; the inactivity timeout is a `Result` failure; `RabbitMqConnectionString` moved to Infrastructure's shared value objects. SystemMonitoring is done: `ISystemMonitor`/`SystemMonitorService` became `SystemMonitor`, around a pure `Sampler` state machine (Starting, Sampling, Finishing) and pure parsers for `/proc` and the PowerShell queries; where to read is decided once at registration; `StartMonitoringAsync` returns a `Result` instead of `SystemMonitoringException`. ApiLoadTesting is done: `IApiLoadTester`/`ApiLoadTestService` became `ApiLoadTester`, whose run is a `Result` railway (find k6, write the script, run it, interpret the exit, summarise); k6's output goes line by line through a pure `OutputReader.Decide`, and the script, the parser, the exit codes and the summary are pure; an abort is an `Outcome` union instead of a flag and a nullable reason; cancelling kills k6. Step 5 is complete.
6. **Orchestration.** Done. `PerformanceTester.Functional` gained `Select`/`SelectMany` over `Task<Result<T, E>>`, so the run reads as one LINQ query: Setup → Warmup → EventTest → ApiTest, with Teardown in a `finally` (once, not cancellable) and Reporting after a measured run. The phase modules, `SharedPhaseDelegates`, the `Dependencies` records, `BuildDependencies` and their delegates became one `Orchestrator`: the slices are constructor dependencies, each phase is a private method, and `PhaseAsync` turns a phase's failure into a `TestRunError`. `PhaseInfo` (an enum, a nullable message and the clock) became the `TestRunProgress` union, whose counts the CLI reads instead of parsing message text. `RunProgress` and `TestReportContent` are pure and unit-tested; the phases' catch-alls are gone. The value objects have `Parse` and no `FromX`. The integration tests use `ProgressRecorder<T>`.
7. **Reporting.** Before the CLI, whose `compare` command uses it. The largest slice (about 5,600 lines), so it is migrated in four PRs, one per part, each adding its part to the slice's `how-it-works.html`:
   - **7a. Report files.** Done. The report's 30 types, 9 to a file under `Models/`, `Shared/` and `Utilities/`, are one type per file: the public report at the root, the files' JSON shapes under `Files/`, the statistics under `Summaries/`. `ReportFiles.Write` and `Read` are pure; `ReportGenerator` and `TestReportLoader` (now an instance in DI, not a static class) only write and read text, returning a `Result`. Dates are written in the invariant culture.
   - **7b. Charts.** Done. The chart is drawn from the `TestReport`'s samples in memory instead of re-reading the files the report had just written; a report read back with `TestReportLoader` draws the same chart, so there is one path. `ChartContent.Build` (pure) decides the panels, series, legends and phases; `PanelDrawing` and `ChartImage` draw them on new plots and encode the PNG; `ChartGenerator` (an instance in DI, not a static class) writes it and returns a `Result`. `ChartDataLoader`, the five plot builders and the second set of file records are gone.
   - **7c. Comparison.** Done. The 680-line `ComparisonReportGenerator` is a small shell at the root: it reads the clock and the .NET version, gets the lines from the pure `ComparisonMarkdown` and writes them, returning a `Result` (the path, or why the file couldn't be written). Under `Comparisons/`, the six tables are data (`Tables`: a `Table` of `Column`s, plain or ranked) written by one `MarkdownTable.Lines`, instead of six copies of the same loop; `Medals` decides each column's podium. The Markdown is byte for byte the same, except that numbers and dates are now in the invariant culture. `ResultsSourceFolder` has `Parse` and no `FromString`. The comparison takes `ReportsToCompare`, never empty: the CLI parses the loaded reports once and warns when there is nothing to compare, instead of an `ArgumentException` guard. Text that enters from outside is cleaned once, where it enters (`ControlCharacters.Clean` in Infrastructure: control characters become spaces), in `ServiceName` and the report loader, so the comparison's `Line`s never hold a line break; the chart and the comparison return a `FilePath`.
   - **7d. System information.** Done. `ISystemInfoDetector` stays (Linux and Windows are two implementations). `SystemInfo`'s four types are one per file at the root; the detectors live under `Linux/` and `Windows/`. They only read files and run commands (`CommandRunner`, which stops a command at its time limit), each a `Result`, and pure parsers decide what the text says: `/proc/cpuinfo`, `/proc/meminfo`, `/etc/os-release`, WSL from `/proc/version`, `lsblk`, PowerShell's JSON (one object or an array) and WMI's answers. The catch-alls are gone: a part that can't be detected is logged and falls back (under WSL2 to the Linux sources, on Windows to WMI), or is unknown, so `GetSystemInfoAsync` always returns a `SystemInfo` instead of `null`, and Orchestration's failure for it is gone. Numbers are read and written in the invariant culture, and the text the machine reports is cleaned where it enters (`ControlCharacters.Clean`, as in 7c). Fixed on the way: under WSL2 a host with one disk or one memory module, a module without a speed, or media types printed as numbers, lost the host's hardware.

   Step 7 is complete.
8. **Cli.** Done. `RunWithHostDelegate` (a lambda capturing the configuration) and `LoadAppConfigurationDelegate` became the `CommandHost` class, which builds a host per command with only that command's services (the Orchestrator starts it in Setup, after it found the service, and stops it in Teardown, as Orchestration's README describes; an unreachable RabbitMQ is now a Setup failure instead of an exception); the configuration and the console are its constructor parameters, the services and the runner each call's. `test` and `compare` are System.CommandLine `Command` subclasses (shell): each gathers its options (text cleaned where it enters), parses them with pure code (`TestOptions.Parse`, `AppConfiguration.Parse`), and either shows why they were rejected or runs `TestRunner` / `ComparisonRunner` (constructor injection), whose outcome is a union (`TestOutcome`, `CompareOutcome`) that the pure `TestOutput` / `CompareOutput` turn into the lines to print and the exit code. The console is one `ConsoleScreen` shared by the log's sink and the commands, around the pure `ProgressLine.Transition` state machine (not started, active with or without a line, stopped), which keeps the progress line at the bottom; the static `ConsoleCoordinator`, `ProgressReporter`, `OrchestratorProgressAdapter` and the unused phase rendering are gone (`ProgressBar.For` decides the line from `TestRunProgress`). The catch-alls are gone: only cancellation (`OperationCanceledException` with the token cancelled) and an unreadable appsettings.json are caught, as values. Everything printed is in the invariant culture. Fixed on the way: an API duration or timeout too long for a `TimeSpan` (`999999999h`) crashed the CLI with an unhandled exception; it is now rejected. The upper bounds the help states (`--api-workers` 1–1000, `--warmup-events` 0–10000, `--warmup-api-calls` 0–1000) are checked, and the CLI reads `RABBITMQ_PASSWORD`, the name the reference services and `run-all-tests.sh` use, instead of `RABBITMQ_PASS`.
9. **Cross-cutting.** Done. Fewer value objects still had `Create` than the 27 counted when this plan was written: the slice steps had moved most of them. The last six (`ProcessId`, `EventCount`, `DatabaseName`, `Port`, `EventsPerSecond`, `ResultsOutputFolder`) have `Parse`, the protected helpers of `Url` and `FolderPath` are `Parse<T>`, and the `Create<T>` aliases of the base classes are gone. `ResultsOutputFolder.FromString`, the last back door, is gone too: the Reporting integration tests parse the folder they created. The clamping arithmetic of `NonNegativeInt` and `NonNegativeDouble` had no caller, so it is removed rather than replaced: counts move on with the derived value object's `Next()`, as they already did, and other sums are arithmetic on `.Value` whose result is not a value object; a test keeps the operators from coming back. No comment cited an old guideline number any more. Fixed on the way: a value object logged with Serilog was written with its `ToString()`, in the machine's culture (`402,39343615826937 events/sec` under German, `−5` under Finnish); the numeric value objects, the messages that quote a rejected number, the inactivity timeout's reason and Orchestration's progress messages are now in the invariant culture. `appsettings.json` names the invariant culture for the log file (it already was, by Serilog's default) and lost its unread `ConnectionStrings` section.
10. **Enforcement.** Enable StyleCop SA1402 (all type kinds in `topLevelTypes`) and SA1649. Consider a small Roslyn analyzer for the [Arguments](../coding-guidelines/project-rules.md#arguments) rule, which is enforced in review until then.
   - **StyleCop.** Done. StyleCop.Analyzers 1.3.180 is referenced once, in `src/Directory.Build.props`, so every project under `src/` gets it, tests included (`Dotnet9.Events`, the reference service's event library that the solution also lists, lives outside `src/` and keeps its own settings). Only SA1402 (all five type kinds in `stylecop.json`'s `topLevelTypes`; records count as classes or structs) and SA1649 are on, as warnings, so `TreatWarningsAsErrors` makes them errors; `StyleCop.globalconfig` turns every other StyleCop rule off, SA0001 by name (it is reported for the whole compilation, which only a global config reaches). The slice steps had already split the production code: the rules reported 20 findings in 12 test files, whose extra types moved to 20 new files (snapshot records in the CLI's E2E tests, xUnit collection definitions in Orchestration's integration tests, sample builders and an enum in Reporting's), moved without other change. Dunet unions pass (their cases are nested), but SA1649 skips every `partial` type, so the file names of unions and `[GeneratedRegex]` classes are still checked in review; all 54 matched when this step was done. Nothing is suppressed.
   - **Folders.** Done (after the StyleCop part). A folder is a namespace: IDE0130 runs in the build (`EnforceCodeStyleInBuild`), with two documented exceptions (the E2E scenarios' namespaces, the `IsExternalInit` polyfill). Test projects mirror the folders: the new `PerformanceTester.Architecture.Tests` checks that `XTests.cs` sits where `X.cs` does, and CI runs it in every build. It found two tests left behind by earlier moves (`CommandRunnerTests`, `Iso8601DateTimeConverterTests`), now moved. A partial type's file name (which SA1649 skips) waits for the analyzer project.
   - **Arguments analyzer.** Not built: whether to build it is the user's decision (asked in the step's PR). The rule stays enforced in review.

About 28 integration-test lookups of delegates (`GetRequiredService<…Delegate>`) change along the way, in the step for the slice they belong to.

## Open questions

- ~~**Known-valid factories.**~~ Decided in round 4: no `FromX` back doors. A value derived from a valid value comes from an operation that can't fail; a value whose source guarantees the rule uses `Parse(...).OrThrow()`. See [project-rules.md](../coding-guidelines/project-rules.md#value-objects).
