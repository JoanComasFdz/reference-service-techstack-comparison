# Architecture

How performance-tester-dotnet is cut into projects, folders and files. It adds to [coding-rules-csharp.md](coding-rules-csharp.md), the baseline. Where code disagrees with it, the code is wrong. The build checks the rules marked (checked); [project-rules.md](project-rules.md#what-the-build-checks) says by what.

## Slices

- **A slice is a project.** It owns its data types and its public API.
- **The data-collection slices never reference each other.** EventPublishing, EventConsuming, ProcessMonitoring, DockerMonitoring, SystemMonitoring and ApiLoadTesting use only `Functional` and `Infrastructure`, the shared kernel, which references no package. (checked)
- **Setup and Reporting reference no slice either.** Reporting has its own plain-number types, the report files' shape. (checked)
- **Orchestration composes the slices** and maps what they measured into Reporting's types. Reporting computes, once, the figures the comparison ranks; the report stores them.
- **The CLI sees only `Functional`, `Infrastructure`, Orchestration and Reporting.** It passes what the user typed as plain values or kernel value objects; Orchestration parses them into the slices' own value objects. A project that would see a slice it isn't allowed through another reference sets `DisableTransitiveProjectReferences`. (checked)
- **A new project, or a new reference between projects, is added to `SliceReferences.Allowed` in the same PR.** (checked)

## Inside a slice

- **A slice's boundary is its public concrete classes, one per job, or its public static methods.** A class holds state or many dependencies, is registered by its `AddXxx()` method and injected by consumers; a job that holds neither is a static method that takes its dependencies as parameters. Both are the slice's shell: they gather, call pure code and act. A pure function may be public as a static method too.
- **Orchestration's `Orchestrator` is a use case:** the whole application behind the CLI's thin `test` command, which turns what the user typed into values and the result into an exit code (the baseline's "the whole application behind its entry point"). It is a class because it has 14 dependencies.
- **Every type is shell, pure code or data.** Shell: the framework's entry points and the public slice classes, ordinary classes with constructor injection and private state, and the `static` classes whose methods take their dependencies as parameters (`ReportGenerator`, `Retry`, `PublishWhileTracking`). Pure code: `static` classes named after what they hold (`CpuUsage`, `ServiceName`), no suffix. Data: records, value objects and unions.
- **An interface exists only when there are several implementations** (`IMachineDetector`: Linux and Windows). Never to mock: tests run against real dependencies. No interface and no named delegate at the slice boundary.
- **Work that runs between two calls returns a `Recording<T>`,** a live object the caller stops, never registered in DI.
- **Dependencies are never bundled:** no records of functions, no `Dependencies` records or `BuildDependencies` factories, no dependencies in a context object, no `IServiceProvider` outside `ServiceCollectionExtensions` and the CLI's `CommandHost`, the composition root, which resolves the class a command calls. A context object carries state, never dependencies.
- **No partial application to wire dependencies.** A stored function (in DI, a record or a field) never captures a dependency, mutable state, per-run configuration or a `CancellationToken`. Dependencies and state are a shell class's constructor parameters and fields; configuration fixed for the app's lifetime may be one too; per-call values are parameters of every call. A lambda used within one call may use its method's parameters.
- **No "Module",** as a suffix or a concept.

## Files and folders

- **One type per file, named after it.** A Dunet union and its nested cases are one type. A `static` class of pure functions is one file. (checked)
- **No grab-bag files** named after a role (`Api.cs`, `Types`, `Models`, `Delegates`).
- **The project root holds the slice's public API:** the class consumers inject, the data it returns, the events it reports, and `ServiceCollectionExtensions`.
- **Everything else is in a folder named after its concept** (`Sampling/`, `Polling/`), even with one file. Never after visibility or role (`Internal/`, `Api/`, `Models/`). The one role folder is `ValueObjects/`.
- **A value object used by several slices lives in `Infrastructure/ValueObjects/`;** one used by a single slice lives in that slice.
- **A folder is a namespace;** E2E scenarios take their domain folder's. (checked)
- **Tests mirror the folders:** tests for `Sampling/Sampler.cs` are in `Sampling/SamplerTests.cs`. (checked)
- **Projects set no warning property;** warnings are errors once, in `src/Directory.Build.props`. (checked)

## The test run

- **The run is forward-only:** Setup, Warmup, EventTest, ApiTest, WriteApiTest, then Reporting, as one `Result` railway of effects: nothing is decided between the phases, every failure ends the run, and stopping halfway does no harm (the baseline's *Failures*). Teardown is not part of the chain: it always runs once the measured phases end, in a `finally`.
