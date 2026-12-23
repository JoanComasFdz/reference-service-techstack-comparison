# PerformanceTester.Analyzers

The project's own Roslyn analyzers, loaded into every project under `src/` by `src/Directory.Build.props`. They follow Roslyn's conventions, not the data and pure-function rules ([exceptions](../../docs/coding-guidelines/project-rules.md#exceptions-to-the-baseline)). Each runs as a warning, so an error under `TreatWarningsAsErrors`, and is never suppressed.

| Id | Rule | Analyzer |
| --- | --- | --- |
| PT0001 | [Arguments](../../docs/coding-guidelines/project-rules.md#arguments) | `ArgumentsAnalyzer.cs`, `Arguments/` |
| PT0002 | A `partial` type's file is named after it ([Files and folders](../../docs/coding-guidelines/architecture.md#files-and-folders)); SA1649 skips `partial` types | `PartialTypeFileNameAnalyzer.cs`, `FileNames/` |
| PT0003 | [Formatting](../../docs/coding-guidelines/project-rules.md#formatting): parameters and arguments wrap all or nothing; an expression body starts on the line of `=>` unless it only forwards to a call or a constructor, or is a collection or a query. Off in E2E scenarios | `WrappingAnalyzer.cs`, `Wrapping/` |

Tests: `PerformanceTester.Analyzers.Tests`, one per shape each rule reports or lets through.

## PT0001 in full

What PT0001 reports and lets through, with examples. The rule itself is in [project-rules.md](../../docs/coding-guidelines/project-rules.md#arguments).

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

