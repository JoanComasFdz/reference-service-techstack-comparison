# Project rules

Rules specific to performance-tester-dotnet. They add to [coding-rules-csharp.md](coding-rules-csharp.md), the baseline. They override it in two places only, each stated as an exception: [forward-only processes](#forward-only-processes) and [absence](#absence). Where code disagrees with either file, the code is wrong.

## Slices

- **A slice is a project.** It owns its data types and its public API. Data-collection slices (EventPublishing, EventConsuming, ProcessMonitoring, DockerMonitoring, SystemMonitoring, ApiLoadTesting) never reference each other; they may use `Functional` and `Infrastructure`, the shared kernel (value objects, `CommandRunner`, `ControlCharacters`), which references no package. Setup (finding the service, clearing its database and queues) and Reporting reference none of them (Reporting has its own types for the report files); both use only `Functional` and `Infrastructure`. Orchestration composes all of them, maps what they measured into Reporting's types (`Results/TestReportContent.cs`) and has Reporting compute, once, the figures the comparison ranks and the chart shows (`ReportSummaries.Complete`, Reporting's `Summaries/`, stored in the report's summary), and the CLI hosts Orchestration. The CLI references only `Functional`, `Infrastructure`, Orchestration and Reporting, and sets `DisableTransitiveProjectReferences`, so the build doesn't let it see the slices Orchestration composes: it passes what the user typed as plain values or kernel value objects (`ApiSettings.Parse`, `MonitoredContainers.Parse`, `ContainerOverrides.Parse`, `PostgresServer`), and Orchestration parses them into the slices' own value objects. Nothing the CLI uses from Orchestration has a slice's type.
- **A slice exposes public concrete classes, one per job,** registered in DI by its `AddXxx()` extension method. Consumers inject them. Most slices have one; Reporting has four (`ReportGenerator`, `ComparisonReportGenerator`, `TestReportLoader`, `ChartGenerator`), plus one pure static function that needs nothing injected, `ReportSummaries.Complete` (the report's summary and monitoring coverage, computed once by Orchestration when the test ends), and Setup three (`ServiceDiscovery`, `DatabaseCleaner`, `QueueCleaner`). Infrastructure has no `AddXxx()`: `CommandRunner`, which the slices share to run short commands, is registered with `TryAddSingleton` by each slice that uses it; its other types need no registration. A slice class may return a `Recording<T>` (Infrastructure) for work that runs between two calls, such as a monitor's sampling: a live object the caller stops, never registered in DI. No named delegates and no interface at the slice boundary.
- **An interface exists only when there are several implementations** (for example `IMachineDetector`, with Linux and Windows implementations). Never to mock: tests run against real dependencies.
- **Inside a slice, every type is one of three things:**
  - **Shell:** the framework's entry points (`BackgroundService`, CLI command) and the public slice class. Ordinary classes with constructor injection and private state. Each unit of work gathers, calls pure code, and acts.
  - **Pure code:** `static` classes of pure functions, named after what they hold (`CpuUsage`, `ServiceName`), with no suffix.
  - **Data:** records, value objects and unions.
- **Dependencies are never bundled.** No records of functions, no `Dependencies` records, no `BuildDependencies` factories, no dependencies in a context object, no `IServiceProvider` outside `ServiceCollectionExtensions`.
- **No partial application to wire dependencies.** A function that is stored (registered in DI, kept in a record or a field) never captures a dependency, mutable state, per-run configuration or a `CancellationToken`. Instead:
  - **Dependencies and state** are constructor parameters and private fields of a shell class. A set of closures sharing a client, a cache or a connection is that class, written as closures: write the class.
  - **Configuration fixed for the app's lifetime** (the platform, a connection string, a sampling interval) may be a constructor parameter too.
  - **Per-call values** (a `TestConfiguration`, the `CancellationToken`, a progress callback) are parameters of every call that needs them, never captured.
  - **A function used within a single call** (a match arm, a LINQ lambda, a lambda passed to a method) may use the enclosing method's own parameters, for example `some => SampleAsync(some.Value, request, stoppingToken)`.
- **No "Module".** Not as a class suffix and not as a concept.

## Files

- **One type per file,** named after the type. This covers classes, records, interfaces, enums and delegates.
- **A Dunet union is one type.** Its cases are nested `partial record`s, so the union and its cases share one file named after the union.
- **A `static` class of pure functions is one file.** It holds one group of related functions.
- **No grab-bag files.** No `Api.cs`, no files whose name describes a role ("Types", "Models", "Delegates") instead of the type inside.
- **The project root holds the slice's public API:** the class consumers inject, the data it returns, the events it reports, and `ServiceCollectionExtensions`. A reader opening the project sees first what they can use.
- **Everything else goes into a folder named after its concept,** such as `Sampling/` for a state machine's types, even when the concept has a single file (`Polling/Retry.cs`). Never a folder named after visibility or role (`Internal/`, `Api/`, `Models/`): the compiler already checks `public` and `internal`, and a folder named after it can drift from the code.
- **A folder is a namespace.** `Sampling/` holds `PerformanceTester.ProcessMonitoring.Sampling`. Its types can use the root's types without a `using`; the root adds one `using` per folder it calls.
- **Value objects live in the slice's `ValueObjects/` folder,** the one role-named folder, shared by every slice.
- **Test projects mirror the folders:** tests for `Sampling/Sampler.cs` live in `Sampling/SamplerTests.cs`.
- **Enforced by the build,** in production and test projects alike. StyleCop.Analyzers, referenced once in `src/Directory.Build.props`, runs two rules as warnings (errors, since `src/Directory.Build.props` sets `TreatWarningsAsErrors` for every project): SA1402, one top-level type per file, counting classes, records, structs, interfaces, enums and delegates (`src/stylecop.json`); and SA1649, the file is named after its type. Every other StyleCop rule is off (`src/StyleCop.globalconfig`). A Dunet union passes: its cases are nested. SA1649 skips `partial` types (Dunet unions, classes with `[GeneratedRegex]`); the project's own analyzer checks their file names instead (PT0002, `src/PerformanceTester.Analyzers`, a warning).
- **The build also checks two folder rules.** A folder is a namespace: IDE0130 runs in the build (`EnforceCodeStyleInBuild` in `src/Directory.Build.props`, the rule in `.editorconfig`), except for the E2E scenarios, whose namespace is their domain folder's. Test projects mirror the folders: `PerformanceTester.Architecture.Tests` fails when `XTests.cs` sits in another folder than `X.cs` in the project it tests (a test named after no type, such as a scenario, is left alone). Which concept folder a type belongs in, and whether it is part of the public API at the root, is checked in review.
- **`PerformanceTester.Architecture.Tests` also checks three project-file rules.** No `.csproj` sets a warning property (`NoWarn`, `TreatWarningsAsErrors`, `WarningsAsErrors`, `WarningsNotAsErrors`): warnings as errors are set once, in `src/Directory.Build.props`, and a warning is fixed in the code. A test project (`*.Tests`, `*.IntegrationTests`, `*.E2E`) references production projects and the shared test helpers (`PerformanceTester.IntegrationTesting`, `PerformanceTester.Testing`), never another test project; a test that needs another slice registers it in its own host. A production project references only what the [Slices](#slices) rule allows (`SliceReferences.Allowed`): a new project, or a new reference between slices, is added to that list in the same PR. That holds for what it sees through a reference's own references too, which .NET passes on (`SliceReferences.SeenIndirectly`): a project that would see one it isn't allowed sets `DisableTransitiveProjectReferences`, as the CLI does.

## Forward-only processes

The baseline asks for a finite state machine when a lifecycle has more than two states. This project makes one exception:

- **A process that only moves forward is a `Result` railway.** When every step either succeeds and hands over to the next one, or fails and ends the process, compose the steps with `Bind`. Use a LINQ query (`from … in … select …`) when a later step needs the output of an earlier one. A `finally` block may still carry out cleanup that must run whatever happened.
- **A process that can go back, repeat or wait for outside events is a state machine.** For example, the Docker stats connection moves from Connected to Disconnected and back to Connecting, and the ProcessMonitoring sampler repeats on every tick.
- **A loop is a Stateful Shell** ([Axiom 27](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-27-stateful-shell.md)). Each turn: gather the observation the current state implies, call a pure `Decide(state, observation)`, then carry out what it returned. `Decide` returns the next step (keep going in a new state, or stop) and a list of actions: a union describing the effects ([Axiom 24](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-24-pure-functions-returning-actions.md)). The shell makes no decisions about the domain: no `if` on what it observed, no flags threaded through the loop. ProcessMonitoring's `Sampler` is the reference example.

The test run in Orchestration is forward-only: Setup → Warmup → EventTest → ApiTest → WriteApiTest → Teardown → Reporting.

## Absence

The baseline says absence is `T?`. This project keeps `Option<T>` from `PerformanceTester.Functional` instead, for now:

- **A value that may be absent as part of the domain is `Option<T>`.** It forces the caller to handle both cases and composes like `Result` (LINQ `Select`/`SelectMany`). C# has no built-in option type, and `T?` means different things for reference and value types ([Axiom 14](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter2/axiom-14-maybe.md) covers the differences).
- **`T?` stays at framework boundaries,** where an API already returns or expects `null`. Convert to `Option<T>` where the value enters the slice's own code.

## Results

- **`Result<TSuccess, TFailure>` comes from `PerformanceTester.Functional`,** a Dunet union. Consume it with `Match` or the combinators (`ValueOr`, `OrThrow`, `MapError`, `Ensure`, `Tap`, the LINQ railway); for a side effect on one case, `Tap` (on `Result` and `Option`), not a `Match` with an empty arm; `IsSuccess`, `SuccessValue` and the like are internal to `Functional`. Add a missing combinator to `PerformanceTester.Functional` rather than checking `IsSuccess` or `IsFailure`.
- **Use `using static` to shorten construction** in a file that produces `Result`s:

  ```csharp
  using static PerformanceTester.Functional.Result<System.TimeSpan, DurationParseError>;

  return new Success(TimeSpan.FromSeconds(value));
  return new Failure(new DurationParseError.Empty());
  ```

  Fully qualify types from other namespaces in the directive. A generic `T` can't be used in `using static`; write `new Result<T, string>.Success(…)` there.

## Value objects

- **Follow the baseline:** a `sealed record`, a private constructor, a `Parse` that returns a `Result`.
- **Every primitive with a rule is a value object,** including the numbers a slice measures (CPU percentage, memory, thread count, a rate, a response time), configuration (a sampling interval) and names (a service name). A primitive with no rule (a timestamp, a raw CPU time read from the operating system) stays a primitive.
  - **The boundary is a slice's public API.** The records a data-collection slice returns (`ProcessMetrics`, `SystemMetrics`, `ApiLoadTestResult`, ...) hold value objects. Orchestration unwraps them into Reporting's types, which are plain numbers: they are the report files' shape, and Reporting only formats, ranks and writes them. Inside a slice, a step's internal record may stay primitive until the public record is built.
- **No back doors.** No `FromInt` / `FromString` that skips the check. Instead:
  - **A value derived from another valid value** comes from an operation on the value object that can't fail: `SampleCount.Zero`, `count.Next()`.
  - **A value whose source or arithmetic guarantees the rule** (a count the operating system reports, `Environment.ProcessorCount`, the result of a clamp or of rounding a non-negative number) is built with `Parse(...).OrThrow()`. `OrThrow` (in `PerformanceTester.Functional`) turns an impossible failure into an exception, because a failure there is a bug. Leave a comment that says why it can't fail. Tests build values the same way.
  - **Input that can be invalid** (configuration, a command line, a file) is parsed and its `Result` composed, never `OrThrow`.
- **A value object used by several slices lives in `Infrastructure/ValueObjects/`** (`ProcessId`, `CpuCount`, `CpuPercent`, `MemoryMB`); one used by a single slice lives in that slice.
- **A pure function about one value object can be a static method on it,** when it builds that value: `ServiceName.FromCommandLine(operatingSystemName, commandLine)`.
- **Override `ToString()`** to return the underlying value, so value objects work in string interpolation and structured logging without `.Value`.
- **Unwrap `.Value` only where a primitive-typed API is called** (an external library, arithmetic, a primitive property). Not "just in case".
- **Share identical validation through a value object family.** A non-sealed base `record` with a `protected` constructor holds `Value`, `ToString()` and a `protected static Parse<T>(value, displayName, factory)`. Each concept is a `sealed record` deriving from it, with a private constructor and a one-line `Parse`. Use it when several value objects validate the same way and could be swapped by mistake at a call site (`RabbitMqContainerName`, `PostgresContainerName`).
- **No unit tests for trivial value objects.** A range or emptiness check is correct by inspection. Test a value object only when its parsing is complex (several steps, a regular expression).

## Shell classes

- **Don't null-check constructor parameters that DI provides.** The container throws before the constructor runs if a service is missing. This doesn't apply to methods called with values from outside.
- **Return early.** Guard clauses instead of nested `if`s.
- **Cancellation is a value.** Wrap each framework wait once, where it is called, so that cancellation comes back as a value (`false`, `None`, a `Cancelled` case) instead of an `OperationCanceledException` the rest of the code has to catch. `await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing)` does this without a try/catch; for a `Task<T>` whose cancellation means "no value", `await task.AwaitCancellationAsNoneAsync()` (Functional) returns the `Option<T>`. Only cancellation becomes a value: a fault is a bug and is rethrown.
  - **The split: a wait inside a monitor or a loop returns a value; the run's cancellation throws.** A monitor's sampling loop (stopped through its `Recording<T>`) and a tracking loop end on cancellation and return what they have. A pipeline step the user cancels (publishing, cleaning, discovery, a retry, a PowerShell read) throws `OperationCanceledException`, documented with `<exception>`, and only the CLI catches it (`TestRunner`, `ComparisonRunner`), to report the command as cancelled.
- **Catch only what the wrapped API throws for an expected outcome,** once, where the API is called, and turn it into a value: for example `InvalidOperationException` (the process exited) and `Win32Exception` (access denied) when reading a process. Never catch `Exception` to carry on: anything unexpected is a bug and propagates. The one allowed catch-all fails whoever is waiting on the work (a `TaskCompletionSource`) and rethrows.

## Arguments

Code reads top to bottom. An argument that builds or computes something has to be read from the inside out, so it gets its own line first. This applies to tests too. It widens the baseline's "a pure call gets its own line, into a named value".

- **No construction as an argument.** `reportProgress(new MonitoringRequested(processId))` becomes `var requested = new MonitoringRequested(processId);` and then `reportProgress(requested);`.
- **No construction nested in a construction.** `new KeepSampling(new Sampling(cpu, count), actions)` becomes `var next = new Sampling(cpu, count);` and then `new KeepSampling(next, actions)`.
- **No call's result as an argument.** `CpuPercent.Parse(Math.Round(cpu, 2))` becomes `var rounded = Math.Round(cpu, 2);` and then `CpuPercent.Parse(rounded)`. A fluent chain is a call's result too: `DurationPattern().Match(duration.Trim().ToLowerInvariant())` becomes `var normalized = duration.Trim().ToLowerInvariant();` and then `DurationPattern().Match(normalized)`.
- **No call under an operator in an argument.** An operator, a cast, `??`, `?:`, a `switch` or `with` expression, or `checked(…)` over a call (or a query expression) is computed inside the argument, and one over a construction or a collection builds it inside the argument: `Math.Max(1, (int)Math.Ceiling(timeout / interval))` becomes `var attempts = Math.Ceiling(timeout / interval);` and then `Math.Max(1, (int)attempts)`.
- **No collection built inside an argument.** Name the collection first: `IReadOnlyList<SamplerAction> actions = [new LogReadFailed(pid, error)];` and then `new StopSampling(actions)`. Constructions are fine as the elements of a named collection.
- **No value that changes on every read hidden in an argument,** not even in text: `Guid.NewGuid()`, `DateTime.Now`/`UtcNow`, `DateTimeOffset.Now`/`UtcNow`, `RunClock.UtcNow` (and calls on them), `Random` and `Stopwatch.GetTimestamp()`. `$"k6-script-{Guid.NewGuid():N}.js"` becomes `var scriptId = Guid.NewGuid();` and then `$"k6-script-{scriptId:N}.js"`. Passing a clock property as it is (`new CpuSample(time, RunClock.UtcNow)`) is fine.
- **Allowed:**
  - fluent chains as statements, which read left to right (`var name = ServiceName.Parse(value).OrThrow();`, `var doubled = items.Where(…).Select(…);`);
  - lambdas, which pass behaviour (`observation.Match(running => …, exited => …)`); a lambda's body follows these rules, except that a short lambda may call a simple member: one call on the lambda's own parameter, or on a member or element of it, whose own arguments are simple, and not a chain (`candidate => new ServiceName(candidate.Trim())`, `parts => KeyValuePair.Create(parts[0].Trim(), parts[1])`; not `path => IsMain(Path.GetFileName(path))` or `line => Read(line.Trim().Split(' '))`);
  - simple expressions: variables, member access, literals (including `[]`), operators over them, `nameof`, `typeof`, `default`;
  - text for people, whatever it calls: an interpolated string, and `+` joining strings or interpolations (`$"The query printed '{output.Trim()}'"`);
  - `TimeSpan.From…` with literal arguments (`TimeSpan.FromSeconds(5)`), which stands in for the literal C# doesn't have;
  - in test projects, in the arguments of xUnit's `Assert`: a chain that reads the value to check (`Assert.Equal(100, json.GetProperty("rate").GetDouble())`), a condition with calls (`Assert.True(Math.Abs(average - 827.6) < 0.1)`, `Assert.False(!name.Contains('_'))`), and a single call as the condition of `Assert.True`/`False`. The act is not a value to check: `Assert.Equal(expected, Sampler.ToProcessMetrics(…))` names the act first;
  - anything inside a builder's fluent expression: one rooted at `new XBuilder(…)` or at a static call on a type whose name ends in `Builder` (`new ThroughputReportBuilder(date).WithSystemInfo(SystemInfoBuilder.CreateDefault()).Build()`). This exception is deliberate, not a step towards removing it;
  - returning a construction (`return new Observation.Running(cpu, memory, threads);`), including as a match arm, as long as its own arguments follow these rules;
  - attribute arguments, which are compile-time constants, and indexer arguments.
- **A value named to avoid inlining sits right above the line that uses it,** with no blank line in between. With several arguments, their declarations form one block directly above the call:

  ```csharp
  var cpu = new CpuSample(process.TotalProcessorTime, RunClock.UtcNow);
  var memory = MemoryMB.Parse(process.WorkingSet64 / BytesPerMegabyte).OrThrow();
  var threadCount = ThreadCount.Parse(process.Threads.Count).OrThrow();
  return new Observation.Running(cpu, memory, threadCount);
  ```

  A comment that explains one of the declarations stays in the block. Tests follow the same rule, act and assert included: a result used on the next line has no blank line before that line, and when a result is only checked after an expected value is built, build the expected value first, so the act and its assertion sit together:

  ```csharp
  var expected = new ProcessMetrics(…);

  var metrics = Sampler.ToProcessMetrics(reading, Baseline, Target);
  Assert.Equal(expected, metrics);
  ```
- **A member that only exists to name a value is declared right above the member that uses it,** for example a private `DefaultValue` above the public `Default` built from it.
- **Where a match arm would break a rule,** move it into a small named method (`running => KeepSamplingFromBaseline(running)`).
- **Enforced by an analyzer, PT0001,** in production and test projects alike (`src/PerformanceTester.Analyzers`, loaded into every project under `src/` by `src/Directory.Build.props`, which also makes `IsTestProject` visible to it). It reports what the rules above forbid in the arguments of a call, a `new` (target-typed too) or a `base(…)` / `this(…)` initialiser (a record's primary constructor base too), and lets through what they allow. Lambda bodies are checked like any other code. It reads only the syntax, so its exceptions are by name: `Assert`, `TimeSpan.From…`, types ending in `Builder`, and the impure values listed above. It runs as a warning (`.editorconfig`), so an error under `TreatWarningsAsErrors`: the build fails on any argument the rule forbids. PT0001, PT0002, SA1402 and SA1649 are never suppressed and have no baseline: fix the code.
- **Checked in review:** that a named value sits right above the line that uses it, and members that only name a value.

## Formatting

- **Always use braces,** for every `if`, `else`, `for`, `foreach`, `while`, `do` and `using`, guard clauses included. `.editorconfig` sets `csharp_prefer_braces = true:warning`.
- **A blank line after every `}`,** except before another `}`, `else`, `catch` or `finally`. A named value and the line that uses it stay together (see [Arguments](#arguments)).
- **Wrap parameters all or nothing:** all on one line, or one per line, in calls, declarations, constructors, `new()` and attributes alike. Never several on a continuation line:

  ```csharp
  var result = await TestReportLoader.LoadFromFolderAsync(folder, cancellationToken);

  _logger.LogWarning(
      "Attempt {Attempt}/{Max} failed, retrying in {Delay}s",
      attempt,
      MaxRetries,
      _retryDelay.TotalSeconds);
  ```

- **An expression body starts on the same line as `=>`.** If it doesn't fit, write a block body. The exception is a member or lambda that only forwards to another call, which may break after `=>`:

  ```csharp
  public override string ToString() => Value.ToString();

  public static Result<InactivityTimeout, string> Parse(string duration) =>
      Parse(duration, "inactivity timeout", v => new InactivityTimeout(v));
  ```

- **`dotnet format --verify-no-changes`** must pass (CI runs it). The blank-line, wrapping and `=>` rules have no analyzer; they are checked in review.

## Culture and time

- **Measurements read one clock, `RunClock.UtcNow`** (Infrastructure/Time): the wall time read once, moved forward by `Stopwatch`, so a duration or a rate between two readings is the time that passed even when the system clock is stepped mid-run (an NTP sync). Only labels read the system clock (`DateTime.UtcNow`, `DateTimeOffset.UtcNow`): the CloudEvent's `time`, when a comparison was generated. `Architecture.Tests` (`WallClockReads`) fails on any other production file that reads it.
- **Report timestamps are UTC:** report file names and the reports' `test_date`. Log lines use the machine's local time (`Cli/appsettings.json` and `ProgressAwareConsoleSink`); the log file adds the UTC offset.
- **Text for people and for files is in the invariant culture:** format numbers and dates with `CultureInfo.InvariantCulture`, in log messages, console output and reports alike, so a run under another culture writes the same text.
- **Text that enters from outside is cleaned once, where it enters:** `ControlCharacters.Clean` (Infrastructure) turns each run of control characters into a space, so a name read from a command line, a report or the machine is always one line.

## Tests

- **Pure code gets unit tests:** values in, values out, no fakes.
- **Shell code gets integration tests** against real PostgreSQL and RabbitMQ (Testcontainers). How they are built: [testing.md](../testing.md).
- **Tests observe a slice's progress through `ProgressRecorder<T>`** (in `PerformanceTester.IntegrationTesting`, folder `Progress/`). Pass `recorder.Report` as the progress callback, then `await recorder.WaitUntilAsync(condition)`. No hand-written locks or `TaskCompletionSource` waiters in tests: the recorder's channel hands reports from the slice's threads to the test.
- **A test that checks the output doesn't depend on the machine's culture runs the code with `Cultures.Under`** (`PerformanceTester.Testing`, shared by the unit-test projects), for example `Cultures.Under(Cultures.German, () => DurationText.Format(duration))`. No copy per test project, and no hand-written `try`/`finally` around `CultureInfo.CurrentCulture`.
- **Wait conditions are pure functions over what was received,** kept in a static class of queries in the test project (for example `ProcessMonitorProgressQueries.CountSamples(received) >= 5`). Assertions on progress use the same queries.

## Documentation

- **Public members of the data-collection slices, Setup and Infrastructure have XML doc comments.** Their projects set `GenerateDocumentationFile`, so a missing one (CS1591) fails the build there; the other projects don't require them.
- **Each slice has a `how-it-works.html`** in its project folder, linked from the slice's README. [ProcessMonitoring's](../../src/PerformanceTester.ProcessMonitoring/how-it-works.html) is the reference example.
- **It explains the slice to someone who hasn't read the code,** with these parts where the slice has them:
  - **The big picture:** the slice's types and what flows between them, coloured by role (shell, pure function, data, outside system).
  - **The lifecycle,** or the state machine if there is one, with its transitions.
  - **One unit of work as gather, decide, act:** what the shell reads, which pure functions decide, and what it then does.
  - **The main pure functions,** made interactive where that helps (a calculator, a step-through of the rules).
  - **What the slice reports:** its events or progress union, case by case.
  - **The files,** each with its role.
- **Animate what moves:** data flowing, state changes, a loop running. Animations are simulations written in the page, and the page says so.
- **It matches the code.** A change to a slice's behaviour or structure updates its page in the same PR.
- **One self-contained file:** no external scripts, styles, fonts or CDNs. It works in light and dark mode and respects `prefers-reduced-motion`.
- **Check it in a browser** before committing: no console errors, every control works, nothing overlaps.
- **It is published, with a preview.** A push to `main` publishes every page to [GitHub Pages](https://joancomasfdz.github.io/reference-service-techstack-comparison/) (`.github/workflows/how-it-works-pages.yml`), at `/<Slice>/`. The README shows the page's first diagram near its top, as `how-it-works-preview-light.webp` and `how-it-works-preview-dark.webp` next to the page, linked to the published page. When that diagram changes, regenerate them: `node scripts/tools/docs/generate-previews.js <Slice>` from the repository root.
