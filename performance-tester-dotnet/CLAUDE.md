# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in the performance-tester-dotnet repository.

## Project Overview

This is a **specialized .NET 11 subsystem** of the larger cross-language performance comparison project. It provides shared infrastructure and testing utilities written in idiomatic .NET 11, following **Vertical Slice Architecture (VSA)** principles.

**Purpose:** Reusable .NET libraries for:
- Integration testing infrastructure (Testcontainers lifecycle management)
- Service discovery and database management utilities
- CloudEvents-compliant event publishing to RabbitMQ
- Performance test orchestration (future phases)

**Relationship to Parent Project:** The parent `/workspace/` directory contains 11 microservice implementations across different languages (Bun, Go, Java, Python, Rust, .NET, etc.). This subsystem provides the .NET-specific testing and infrastructure tooling.

## Quick Start

### Prerequisites

- .NET 11.0 SDK
- k6 (for API load testing tests)
- Docker (must be running)
- Docker Compose (for infrastructure)

### Build All Projects

```bash
cd /workspace/performance-tester-dotnet
dotnet build
```

### Run All Tests

```bash
# Run full test suite (takes ~1-2 minutes)
dotnet test

# Run with detailed output
dotnet test --logger "console;verbosity=detailed"

# Run specific test project
dotnet test src/PerformanceTester.IntegrationTesting.Tests
```

### Performance Expectations

- **First test execution:** ~20-25 seconds (Testcontainers startup + health checks)
- **Subsequent tests:** ~100ms overhead per test (DI container creation)
- **Full Phase 0+1+2 suite:** ~1-2 minutes

## Architecture

### Vertical Slice Architecture (VSA)

This project follows **Vertical Slice Architecture** rather than traditional layered architecture:

- ✅ Each slice owns its models (no central "Core" project)
- ✅ Each slice exposes a public concrete class that consumers inject (no named delegates, no single-implementation interfaces)
- ✅ Each slice has its own DI registration method (`AddXxx()`)
- ✅ Maximum independence between slices
- ✅ Each slice can be developed and tested in isolation

**Why VSA?**
- Self-contained capabilities (each slice does one thing well)
- Producer-owned contracts (no shared model layer)
- Better testability (isolated integration tests per slice)
- Clear ownership boundaries (no coupling through shared layer)

### Solution Structure

```
PerformanceTester.sln (39 projects)
│
├── Shared Libraries
│   ├── PerformanceTester.Functional/              # Result<T>, Option<T>, Unit (dunet)
│   ├── PerformanceTester.Common/                  # Cross-platform utilities (netstandard2.0)
│   ├── PerformanceTester.Analyzers/               # Roslyn analyzers for the project rules (PT0001: Arguments; PT0002: a partial type's file name), loaded into every project
│   └── PerformanceTester.Analyzers.Tests/
│
├── Foundation Layer
│   ├── PerformanceTester.IntegrationTesting/      # Container lifecycle management
│   ├── PerformanceTester.Testing/                 # Helpers shared by the unit-test projects (Cultures); no containers
│   ├── PerformanceTester.Architecture.Tests/      # Checks the source tree: each test sits in the folder that mirrors its type
│   └── PerformanceTester.IntegrationTesting.Tests/
│
├── Phase 1: Infrastructure
│   ├── PerformanceTester.Infrastructure/          # Service discovery, DB, RabbitMQ mgmt
│   └── PerformanceTester.Infrastructure.IntegrationTests/
│
├── Phase 2: Data Collection Slices
│   ├── PerformanceTester.EventPublishing/         # CloudEvents to RabbitMQ
│   ├── PerformanceTester.EventPublishing.IntegrationTests/
│   ├── PerformanceTester.EventPublishing.Tests/      # Unit tests for its pure functions
│   ├── PerformanceTester.EventConsuming/          # RabbitMQ consumer with inactivity timeout
│   ├── PerformanceTester.EventConsuming.IntegrationTests/
│   ├── PerformanceTester.EventConsuming.Tests/       # Unit tests for its pure functions
│   ├── PerformanceTester.ProcessMonitoring/       # CPU, memory, threads monitoring
│   ├── PerformanceTester.ProcessMonitoring.IntegrationTests/
│   ├── PerformanceTester.ProcessMonitoring.Tests/    # Unit tests for its pure functions
│   ├── PerformanceTester.DockerMonitoring/        # Docker container stats
│   ├── PerformanceTester.DockerMonitoring.IntegrationTests/
│   ├── PerformanceTester.DockerMonitoring.Tests/     # Unit tests for its pure functions
│   ├── PerformanceTester.SystemMonitoring/        # System-wide CPU, memory, disk monitoring
│   ├── PerformanceTester.SystemMonitoring.IntegrationTests/
│   ├── PerformanceTester.SystemMonitoring.Tests/     # Unit tests for its pure functions
│   ├── PerformanceTester.ApiLoadTesting/          # k6 integration
│   ├── PerformanceTester.ApiLoadTesting.IntegrationTests/
│   └── PerformanceTester.ApiLoadTesting.Tests/       # Unit tests for its pure functions
│
├── Phase 3: Reporting
│   ├── PerformanceTester.Reporting/               # JSON reports, PNG charts, comparisons
│   ├── PerformanceTester.Reporting.IntegrationTests/
│   └── PerformanceTester.Reporting.Tests/            # Unit tests for its pure functions
│
├── Phase 4: Orchestration
│   ├── PerformanceTester.Orchestration/           # Test workflow coordination
│   ├── PerformanceTester.Orchestration.IntegrationTests/
│   └── PerformanceTester.Orchestration.Tests/        # Unit tests for its pure functions
│
└── Phase 5: CLI
    ├── PerformanceTester.Cli/                     # Command-line interface (test + compare)
    ├── PerformanceTester.Cli.Tests/                  # Unit tests for its pure functions
    └── PerformanceTester.Cli.E2E/                 # Runs the real CLI end to end (see its E2E-TEST-CODE-RULES.md)
```

### Project Dependencies

```
Phase 0: IntegrationTesting + Common (foundation)
    ↓
Phase 1: Infrastructure (service discovery, DB, RabbitMQ utilities)
    ↓
Phase 2: [6 Independent Slices]
    ├─ EventPublishing (owns CloudEvent)
    ├─ EventConsuming (owns ThroughputSample)
    ├─ ProcessMonitoring (owns ProcessMetrics)
    ├─ DockerMonitoring (owns DockerMetrics)
    ├─ SystemMonitoring (owns SystemMetrics)
    └─ ApiLoadTesting (owns K6Result)
    ↓
Phase 3: Reporting (aggregates data from all slices)
    ↓
Phase 4: Orchestration (coordinates all slices)
    ↓
Phase 5: CLI (entry point)
```

**Key Insight:** Data-collection slices never reference each other. They may use `Functional` and the shared value objects in `Infrastructure`; Reporting reads their data types and Orchestration composes them. Only test projects depend on `IntegrationTesting` for shared infrastructure.

## Slices

All phases (0–5) are complete. The architecture is being migrated from named delegates and "module" static classes to the shell/core split in the [coding guidelines](docs/coding-guidelines/CODING_GUIDELINES.md); the order is in [the migration plan](docs/plans/2026-12-16-functional-architecture-plan.md). The "Current public API" column shows what consumers use today.

| Slice | Owns | Current public API | Migrated |
|---|---|---|---|
| IntegrationTesting | Testcontainers lifecycle (`ContainerManager`, `IntegrationTestBase`) for test projects | classes | n/a |
| Functional | `Result<TSuccess, TFailure>`, `Unit`, `Option<T>`, combinators | types | n/a |
| Testing | Helpers the unit-test projects share: `Cultures.Under(culture, run)` runs code under another culture (`Cultures.German`, `Cultures.Finnish`) | static class | n/a |
| Infrastructure | Service discovery (finds the PID listening on a port), database clearing, RabbitMQ queue purging; the value objects shared by several slices | classes (`ServiceDiscovery`, `DatabaseCleaner`, `QueueCleaner`) | yes |
| EventPublishing | CloudEvents publishing to RabbitMQ (`PublishMetrics`) | class (`EventPublisher`) | yes |
| EventConsuming | Consumption with inactivity timeout, throughput samples (`EventThroughputSample`) | class (`EventConsumer`) | yes |
| ProcessMonitoring | Process CPU, memory, threads (`ProcessMetrics`) | class (`ProcessMonitor`) | yes |
| DockerMonitoring | Container stats for RabbitMQ and PostgreSQL (`DockerMetrics`), reconnecting with backoff | class (`DockerMonitor`) | yes |
| SystemMonitoring | System-wide CPU and memory (`SystemMetrics`), from `/proc` or the Windows host | class (`SystemMonitor`) | yes |
| ApiLoadTesting | k6 load test (`ApiLoadTestResult`), aborted after consecutive failures | class (`ApiLoadTester`) | yes |
| Reporting | JSON reports, PNG charts, Markdown comparison, system info | classes (`ReportGenerator`, `TestReportLoader`, `ChartGenerator`, `ComparisonReportGenerator`) and `ISystemInfoDetector` (Linux and Windows) | yes |
| Orchestration | The test run: Setup → Warmup → EventTest → ApiTest → Teardown → Reporting (`TestConfiguration`, `TestRunProgress`, `TestReport`) | class (`Orchestrator`) | yes |
| Cli | `test` and `compare` commands (System.CommandLine `Command`s, each running in a host built for it by `CommandHost`), the console with its progress line; `Cli.Tests` unit-tests the pure parts, `Cli.E2E` runs the real CLI against a fake service (rules: `src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md`) | executable | yes |

Behaviour worth knowing:

- **Service discovery** finds the PID listening on the service's port (`lsof`, falling back to `ss`, on Linux; a Windows finder on Windows). The platform is chosen once, at DI registration.
- **Database clearing** discovers tables dynamically (no hardcoded names) and retries.
- **Event publishing** sends CloudEvents v1.0 to the topic exchange `referenceservice.comparison` with routing key `instrument.status.changed`, persistent delivery, random device IDs DEVICE-001 to DEVICE-999.
- **Event consuming** uses an inactivity timeout (time since the last event) instead of an absolute timeout, so slow but progressing services complete.
- **Process monitoring** starts deferred: the host starts first, Orchestration finds the PID, then starts monitoring. It samples every 500 ms.
- **Integration test containers** start once per test session, are health-checked before use, and are never stopped; each test gets a fresh DI container.

## Common Development Tasks

### Adding a New Slice (Phase 3+)

1. **Create production project:**
   ```bash
   dotnet new classlib -n PerformanceTester.YourSlice
   dotnet sln add src/PerformanceTester.YourSlice
   ```

2. **Create integration test project:**
   ```bash
   dotnet new xunit -n PerformanceTester.YourSlice.IntegrationTests
   dotnet sln add src/PerformanceTester.YourSlice.IntegrationTests
   ```

3. **Add reference to IntegrationTesting (test project only):**
   ```bash
   cd src/PerformanceTester.YourSlice.IntegrationTests
   dotnet add reference ../PerformanceTester.IntegrationTesting
   ```

4. **Create slice-specific integration test base:**
   ```csharp
   public class IntegrationTest : IntegrationTestBase
   {
       protected System System { get; }

       public IntegrationTest(ITestOutputHelper output) : base(output)
       {
           System = new System(Output);
       }
   }
   ```

5. **Follow VSA principles and the [project rules](docs/coding-guidelines/project-rules.md):**
   - ✅ Own your models (no shared Core project)
   - ✅ Expose a public concrete class for consumers (`YourSlice`); an interface only if there are several implementations
   - ✅ Provide DI extension method (`AddYourSlice()`)
   - ✅ Keep slice independent (no project references to other slices)
   - ✅ Shell classes gather, call pure static functions, and act; one type per file (the build checks it, see [One type per file](#one-type-per-file-enforced-by-stylecop))
   - ✅ Add a `how-it-works.html` that explains the slice, linked from its README (see the project rules' Documentation section)

### Test Project Dependencies (Anti-Pattern Warning)

**CRITICAL: Test projects should NEVER reference other test projects.**

**Anti-Pattern (DON'T DO THIS):**
```csharp
// ❌ BAD: EventConsuming.IntegrationTests referencing EventPublishing.IntegrationTests
<ProjectReference Include="..\PerformanceTester.EventPublishing.IntegrationTests\..." />

// In test code:
public EventPublishing.IntegrationTests.Infrastructure.EventPublishing EventPublishing { get; }
await System.EventPublishing.Publisher.PublishEventsAsync(count);
```

**Why This Is Wrong:**
- Creates coupling between test projects
- Test infrastructure is not meant to be reused across projects
- Violates VSA principle of slice independence
- Makes test projects dependent on internal implementation details of other test projects

**Correct Pattern (DO THIS):**
```csharp
// ✅ GOOD: Reference the production library directly
<ProjectReference Include="..\PerformanceTester.EventPublishing\..." />

// In test infrastructure (e.g., EventConsumingSystem.cs):
private IHost? _eventPublisherHost;
public EventPublisher EventPublisher { get; private set; } = null!;

protected override void InitializeSystem()
{
    // Create production services via DI
    var builder = Host.CreateApplicationBuilder();
    builder.Services.AddEventPublishing(base.RabbitMQ.ConnectionString);
    _eventPublisherHost = builder.Build();

    // Resolve the slice's public class
    this.EventPublisher = _eventPublisherHost.Services.GetRequiredService<EventPublisher>();

    // Initialize if needed (e.g., connect to RabbitMQ)
    this.EventPublisher.ConnectAsync().GetAwaiter().GetResult();
}
```

The example shows the target shape. Until a slice is migrated, resolve whatever it exposes today (see [Slices](#slices)).

**Benefits of Correct Pattern:**
- ✅ No test-to-test coupling
- ✅ Tests use production code (better integration testing)
- ✅ Follows VSA principles (slices remain independent)
- ✅ Exposes real API that production consumers will use

**When You Need Services from Another Slice in Tests:**
1. **First choice:** Reference the production library, not the test library
2. Create your own test infrastructure setup using the production API
3. Use DI to initialize production services in your test System class
4. Never expose or depend on another slice's test infrastructure

**Example Use Case:**
EventConsuming tests need to publish events to test consumption. Instead of depending on EventPublishing.IntegrationTests infrastructure, they:
1. Reference `PerformanceTester.EventPublishing` (production)
2. Create `IHost` with `AddEventPublishing()` (production DI setup)
3. Resolve the slice's public API from the production DI container
4. Use the same API that production code will use

This ensures EventConsuming tests are testing against the real EventPublishing API, not a test wrapper.

### Running Specific Tests

```bash
# Run single test class
dotnet test --filter "FullyQualifiedName~EventPublisherTests"

# Run single test method
dotnet test --filter "FullyQualifiedName~EventPublisherTests.PublishEventsAsync_ShouldPublishCorrectNumberOfEvents"

# Run all tests in a project
dotnet test src/PerformanceTester.Infrastructure.IntegrationTests
```

### Building Individual Projects

```bash
# Build specific project
dotnet build src/PerformanceTester.Infrastructure

# Build in Release mode
dotnet build -c Release

# Clean build artifacts
dotnet clean
```

### Troubleshooting Integration Tests

**Problem: "Docker endpoint not responding"**
```bash
# Check Docker is running
docker ps

# Restart Docker daemon
sudo systemctl restart docker  # Linux
# or use Docker Desktop (Windows/Mac)
```

**Problem: "Testcontainers timeout after 30 seconds"**
- Docker may be slow pulling images on first run
- Check Docker logs: `docker logs <container_id>`
- Increase timeout in ContainerManager if needed

**Problem: "Port already in use"**
- Testcontainers assigns random ports automatically
- Check for orphaned containers: `docker ps -a`
- Clean up: `docker rm -f $(docker ps -aq)`

**Problem: "RabbitMQ connection refused"**
- Ensure RabbitMQ container health check passed
- ContainerManager waits for health check before returning
- Check logs in test output (xUnit integration enabled)

### Viewing Test Output with Logs

Integration tests capture structured logs via xUnit output:

```bash
# Run tests with verbose output to see logs
dotnet test --logger "console;verbosity=detailed"
```

Example output:
```
[2025-01-10 12:34:56] ℹ️ ContainerManager: Starting PostgreSQL container...
[2025-01-10 12:34:57] ✓ ContainerManager: PostgreSQL healthy (localhost:54321)
[2025-01-10 12:34:57] ℹ️ ContainerManager: Starting RabbitMQ container...
[2025-01-10 12:35:00] ✓ ContainerManager: RabbitMQ healthy (localhost:54322)
```

## Key Design Decisions

### Why Integration-First Testing?

- **Real dependencies:** Uses actual PostgreSQL and RabbitMQ containers (via Testcontainers)
- **No mocking:** Tests verify real behavior, not mock implementations
- **Confidence:** If integration tests pass, code works in production
- **Trade-off:** Slower tests (~1-2 minutes) vs unit tests (~seconds)

**When to use unit tests:**
- Pure logic functions (no I/O)
- Complex algorithms
- Edge cases

**When to use integration tests:**
- Database operations
- RabbitMQ publishing/consuming
- External process interactions
- Service discovery

### Why Testcontainers?

- **No manual setup:** Containers start/stop automatically
- **Isolated:** Each test run gets fresh containers
- **CI-friendly:** Works in GitHub Actions, GitLab CI, etc.
- **Realistic:** Tests use real PostgreSQL/RabbitMQ, not in-memory fakes

### Why Vertical Slice Architecture?

**Alternative Considered:** Traditional layered architecture (Core → Infrastructure → Application)

**Why VSA is Better Here:**

1. **Self-contained capabilities:** Each slice does one thing (publish events, monitor processes, etc.)
2. **Producer-owned contracts:** EventPublishing owns CloudEvent model, consumers depend on it
3. **Parallel development:** 6 slices in Phase 2 can be built simultaneously
4. **Better testability:** Each slice has isolated integration tests
5. **No coupling:** No central "Core" project that everything depends on

**Trade-offs:**
- ❌ More projects in solution (14 projects vs ~5 in layered)
- ✅ But each project is smaller and focused
- ❌ Some duplication (each slice registers its own DI)
- ✅ But no coupling through shared layer

### Container Lifecycle Philosophy

**Key Decision:** Containers start once and never stop during test session.

**Why?**
- PostgreSQL startup: ~5-10 seconds
- RabbitMQ startup: ~8-12 seconds
- Total: ~20 seconds per test if restarted each time
- With singleton: Only 20 seconds for entire test suite

**How?**
- `ContainerManager` is singleton (one instance per test run)
- `EnsureStartedAsync()` is idempotent (safe to call multiple times)
- First test pays startup cost, subsequent tests reuse containers

**Trade-off:**
- ❌ Tests not 100% isolated (share containers)
- ✅ But each test gets fresh DI container
- ✅ Test execution time reduced from minutes to seconds

### Why No Hardcoded Connection Strings?

**Design Principle:** All infrastructure projects accept connection strings as constructor parameters (via DI).

**Benefits:**
- ✅ Testable (inject Testcontainers connection strings)
- ✅ Configurable (the CLI builds them from the `POSTGRES_*` and `RABBITMQ_*` environment variables, or their `PERFTEST_`-prefixed overrides: `AppConfiguration.Parse`)
- ✅ Secure (no credentials in code)

**Pattern:**
```csharp
// DI registration (the CLI, through AddOrchestration)
services.AddInfrastructure(
    postgresConnectionString: appConfiguration.PostgresConnectionString,
    rabbitMqConnectionString: appConfiguration.RabbitMqConnectionString
);

// In tests
builder.Services.AddInfrastructure(
    postgresConnectionString: postgresContainer.GetConnectionString(),
    rabbitMqConnectionString: $"amqp://admin:admin@{rabbitContainer.Hostname}:{rabbitContainer.GetMappedPublicPort(5672)}"
);
```

## Code Quality Standards

**Coding rules:** [CODING_GUIDELINES.md](docs/coding-guidelines/CODING_GUIDELINES.md). The baseline is [coding-rules-csharp.md](docs/coding-guidelines/coding-rules-csharp.md) (from the Coding Playbook, kept unchanged); project-specific rules are in [project-rules.md](docs/coding-guidelines/project-rules.md). Follow both when writing or reviewing code.

### Formatting Rules (enforced by `.editorconfig`)

1. **Always use braces** in `if`/`else`/`for`/`foreach`/`while`/`using` — even for single-line bodies. Enforced by `csharp_prefer_braces = true:warning`.
2. **Blank line after `}`** — every closing brace must be followed by a blank line, except before another `}`, `else`, `catch`, or `finally`. Enforced by convention (see [06-formatting](docs/coding-guidelines/06-formatting/)).

Run `dotnet format` to auto-fix `.editorconfig`-enforced violations.

### One type per file (enforced by StyleCop)

Every project under `src/`, production and test, references StyleCop.Analyzers through `src/Directory.Build.props`, with two rules on as warnings (errors, since every project builds with `TreatWarningsAsErrors`):

- **SA1402:** a file holds one top-level type: class, record, struct, interface, enum or delegate (`src/stylecop.json`). A Dunet union is one type, since its cases are nested.
- **SA1649:** the file is named after its type. StyleCop skips `partial` types here (Dunet unions, classes with `[GeneratedRegex]`); the project's analyzer checks those instead (**PT0002**, a warning, in `src/PerformanceTester.Analyzers`). A generic type's file is named without its parameters (`Result.cs`).

Every other StyleCop rule is off (`src/StyleCop.globalconfig`).

### Folders (enforced by IDE0130 and Architecture.Tests)

- **A folder is a namespace:** IDE0130 runs in the build (`EnforceCodeStyleInBuild` in `src/Directory.Build.props`; the rule in `.editorconfig`). Two exceptions: the E2E scenarios keep their domain folder's namespace (`.editorconfig` section), and the `IsExternalInit` polyfill must live in `System.Runtime.CompilerServices` (a `#pragma`).
- **Tests mirror the folders:** `PerformanceTester.Architecture.Tests` fails when `XTests.cs` is not in the folder that mirrors `X.cs` in the project it tests. It reads the source tree instead of referencing projects, so CI runs it in every build (`ALWAYS_BUILT` in `.github/scripts/select-dotnet-projects.py`).

Which concept folder a type belongs in is still checked in review; see the [Files](docs/coding-guidelines/project-rules.md#files) rules.

### Arguments (suggested by PT0001)

The [Arguments](docs/coding-guidelines/project-rules.md#arguments) rule (no construction, call result, chain, call under an operator, inline collection or hidden impure value as an argument) is checked by the project's own analyzer, `src/PerformanceTester.Analyzers`, which `src/Directory.Build.props` loads into every other project under `src/`. Its one rule, PT0001, runs at `suggestion` severity (`.editorconfig`) until the existing findings are fixed, then as a warning. It lets through lambdas, simple expressions, text for people (interpolations and string `+`, unless they hide `Guid.NewGuid()`, the clock or `Random`), `TimeSpan.From…(literal)`, a short lambda calling one member of its parameter and, in test projects (`IsTestProject`), chains and conditions passed to `Assert.*`. For now it also lets through anything inside a `…Builder` fluent expression; that exception is temporary. To list every finding, build once with `dotnet_diagnostic.PT0001.severity = warning` and `-p:TreatWarningsAsErrors=false`. Where a named value sits (right above the line that uses it) is still checked in review. Write new code so PT0001 reports nothing.

### Zero Warnings Policy

All projects must compile with **zero warnings**. The build enforces it: `src/Directory.Build.props` sets `TreatWarningsAsErrors` for every project under `src/`, so any warning fails the build, locally and in CI. Don't set it, or `NoWarn`, in a project file.

**Why?**
- Warnings indicate potential bugs or code quality issues
- Warnings are noise that hide real problems
- "Broken windows" theory: tolerance of warnings leads to more warnings

**Common Warnings to Fix:**

**.NET Specific:**
```csharp
// ❌ Warning CS8618: Non-nullable field must contain non-null value when exiting constructor
public string Name { get; set; }

// ✅ Fix: Make nullable or initialize
public string Name { get; set; } = string.Empty;
// or
public string? Name { get; set; }
```

```csharp
// ❌ Warning CS1998: Async method lacks 'await' operators
public async Task DoSomethingAsync() { DoSomething(); }

// ✅ Fix: Remove async or add await
public Task DoSomethingAsync() { DoSomething(); return Task.CompletedTask; }
```

**When to Suppress (Rarely):**
```csharp
// Only when genuinely justified with clear documentation
#pragma warning disable CS1591 // Missing XML comment for publicly visible type
public class InternalHelper { }
#pragma warning restore CS1591
```

### Nullable Reference Types

All projects enable nullable reference types (NRT):

```xml
<PropertyGroup>
  <Nullable>enable</Nullable>
</PropertyGroup>
```

**Benefits:**
- Compile-time null safety
- Fewer NullReferenceExceptions at runtime
- Self-documenting (nullable intent explicit)

**Usage:**
```csharp
// Non-nullable (guaranteed non-null)
public string Name { get; set; } = string.Empty;

// Nullable (may be null)
public string? Description { get; set; }

// Null-forgiving operator (when you know it's not null)
var value = possiblyNull!.ToString();
```

### Timestamp Convention

All timestamps in this project use **UTC (Coordinated Universal Time)**:

- Report filenames: `test-report-20260130_205524-servicename.json` (UTC)
- JSON `test_date` fields: `"2026-01-30 20:55:24"` (UTC, no timezone indicator)
- Log output: `[15:28:29Z INFO]` (UTC with Z suffix)

**Why UTC?**
- Unambiguous across timezones
- Easy to compare reports from different machines
- Industry standard for metrics and logging

**Converting to local time:**
- Windows: Use PowerShell `[DateTime]::Parse("2026-01-30 20:55:24").ToLocalTime()`
- Linux: Use `date -d "2026-01-30 20:55:24 UTC" +"%Y-%m-%d %H:%M:%S %Z"`

### Naming Conventions

Follow .NET naming conventions:

- **Classes/Interfaces/Methods:** PascalCase (`EventPublisher`, `IEventPublisher`, `PublishEventsAsync`)
- **Parameters/Local Variables:** camelCase (`connectionString`, `eventCount`)
- **Constants:** PascalCase (`MaxRetryAttempts`)
- **Private Fields:** `_camelCase` (`_connection`, `_logger`)
- **Async Methods:** Suffix with `Async` (`PublishEventsAsync`, not `PublishEvents`)

### Test Naming Conventions

Follow xUnit best practices:

```csharp
// Pattern: MethodName_Scenario_ExpectedBehavior
[Fact]
public async Task PublishEventsAsync_WithValidCount_ShouldPublishCorrectNumberOfEvents()
{
    // Arrange
    var count = 100;

    // Act
    var metrics = await System.EventPublisher.PublishEventsAsync(count);

    // Assert
    metrics.EventCount.Should().Be(count);
}
```

**Why This Pattern?**
- ✅ Test intent clear from name
- ✅ Failure messages self-documenting
- ✅ Easy to find specific test

### Asserting.That Pattern (Custom Assertion Extensions)

This project uses a custom fluent assertion pattern via `Asserting.That()` for testing infrastructure classes.

**Core Principle:** **Always extend the infrastructure class itself, not the values it returns.**

**Why This Pattern?**
- ✅ Better encapsulation (assertions access infrastructure directly)
- ✅ Single responsibility (infrastructure class manages its own validation)
- ✅ Type safety (compile-time checking of assertion target)
- ✅ Consistency (all assertions follow same pattern)
- ✅ Readability (test intent clear from assertion method name)

---

#### Pattern 1: Asserting on Values Returned by Infrastructure

**❌ INCORRECT - Asserting on the return value:**

```csharp
// DON'T: Get return value first, then assert on it
var samples = System.EventConsuming.Consumer.GetThroughputSamples();
Asserting.That(samples).HasSamples();  // Wrong! Asserting on return value
```

**✅ CORRECT - Assert on the infrastructure class:**

```csharp
// DO: Assert directly on the infrastructure class
Asserting.That(System.EventConsuming.Consumer).HasValidThroughputSamples();
```

**Implementation:**

```csharp
public static class EventConsumingAssertions
{
    /// <summary>
    /// Asserts that throughput samples were collected, each with a non-negative rate.
    /// </summary>
    public static AssertingThat<EventConsumer> HasValidThroughputSamples(this AssertingThat<EventConsumer> assertingThat)
    {
        // Get the value internally (not exposed to caller)
        var samples = assertingThat.InstanceToAssert.GetThroughputSamples();
        Assert.NotEmpty(samples);
        foreach (var sample in samples)
        {
            Assert.True(sample.ThroughputEventsPerSecond >= 0, $"Throughput cannot be negative: {sample.ThroughputEventsPerSecond}");
        }

        return assertingThat;
    }
}
```

**Key Points:**
- Extension method operates on `AssertingThat<EventConsumer>` (the slice's class)
- Gets return value internally via `assertingThat.InstanceToAssert`
- Caller never sees the intermediate value

---

#### Pattern 2: Asserting on Failures with Complex Validation

**❌ INCORRECT - Unwrapping the result in the test:**

```csharp
// DON'T: Call, unwrap the Result and check the message in the test
var tracked = await System.EventConsuming.Consumer.TrackEventsAsync(ten, TimeSpan.FromSeconds(2), _ => { });
var failure = Assert.IsType<Result<Unit, string>.Failure>(tracked);
Assert.Contains("Inactivity timeout expired", failure.Error);
Assert.Contains("0/10", failure.Error);
```

**✅ CORRECT - Encapsulate in assertion extension:**

```csharp
// DO: Encapsulate the call and the failure's validation in a custom assertion
await Asserting.That(System.EventConsuming.Consumer)
    .TimesOutTracking(ten, inactivityTimeout: TimeSpan.FromSeconds(2), expectedReceivedCount: 0);
```

**Implementation:**

```csharp
public static class EventConsumingAssertions
{
    /// <summary>
    /// Asserts that tracking fails with the inactivity timeout message: a failure value, not an exception.
    /// </summary>
    public static async Task TimesOutTracking(
        this AssertingThat<EventConsumer> assertingThat,
        EventCount expectedCount,
        TimeSpan inactivityTimeout,
        int expectedReceivedCount)
    {
        var tracked = await assertingThat.InstanceToAssert.TrackEventsAsync(expectedCount, inactivityTimeout, _ => { });
        var failure = Assert.IsType<Result<Unit, string>.Failure>(tracked);
        Assert.Contains("Inactivity timeout expired", failure.Error);
        Assert.Contains($"{expectedReceivedCount}/{expectedCount}", failure.Error);
    }
}
```

**Key Points:**
- Extension method operates on `AssertingThat<EventConsumer>` (the slice's class)
- Encapsulates both the failure case and its message
- Provides clear, domain-specific assertion name
- Reusable across multiple tests

---

#### Pattern 3: Asserting on Simple Exceptions

Exceptions are for bugs in the caller (an argument out of range, a call before connecting) and for cancellation; expected outcomes are `Result` failures (Pattern 2).

**❌ INCORRECT - Using raw Assert.ThrowsAsync:**

```csharp
// DON'T: Use raw xUnit assert even for simple cases
await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
    () => System.EventConsuming.Consumer.TrackEventsAsync(ten, TimeSpan.FromSeconds(-1), _ => { }));
```

**✅ CORRECT - Encapsulate in assertion extension:**

```csharp
// DO: Create specific assertion even for simple validation
await Asserting.That(System.EventConsuming.Consumer).ThrowsArgumentOutOfRangeForTimeout(TimeSpan.FromSeconds(-1));
```

**Implementation:**

```csharp
public static class EventConsumingAssertions
{
    /// <summary>
    /// Asserts that tracking with <paramref name="invalidTimeout"/> throws <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    public static async Task ThrowsArgumentOutOfRangeForTimeout(
        this AssertingThat<EventConsumer> assertingThat,
        TimeSpan invalidTimeout)
    {
        var ten = EventCount.Parse(10).OrThrow();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => assertingThat.InstanceToAssert.TrackEventsAsync(ten, invalidTimeout, _ => { }));
    }
}
```

**Key Points:**
- Even simple exception assertions should be encapsulated
- Provides clear test intent through method name
- Keeps test code clean and readable
- Makes it easy to add message validation later if needed

---

#### General Guidelines

**When to Create Assertion Extensions:**

1. ✅ **Always** when asserting on values returned by infrastructure methods
2. ✅ **Always** when asserting on exceptions thrown by infrastructure methods
3. ✅ **Always** when validation logic is complex (multiple Assert calls)
4. ✅ **Always** when the same assertion is used in multiple tests

**Assertion Extension Checklist:**

- [ ] Extends `AssertingThat<TInfrastructure>` (not return value types)
- [ ] Returns `Task` (not `Task<TResult>`)
- [ ] Has clear, domain-specific name describing what it validates
- [ ] Has XML documentation explaining what it asserts
- [ ] Located in test project (e.g., `EventConsumingAssertions.cs`)
- [ ] Uses `assertingThat.InstanceToAssert` to access infrastructure
- [ ] Encapsulates all validation logic (caller doesn't see intermediate values)

**Reference:** See [02.INTEGRATION_TEST_DESIGN.md](docs/02.INTEGRATION_TEST_DESIGN.md) for the complete architectural rationale behind this pattern.

## Dependencies & Versions

### Required Tools

- **.NET 11.0 SDK** (pinned via `global.json`, `rollForward: latestFeature`)
  - The benchmarked services `implementations/dotnet9*` still need the .NET 9 SDK; both are installed side by side
- **Docker** (minimum version: 20.10)
- **Docker Compose** (for infrastructure)
- **k6** (API load testing slice and its integration tests)

### Key NuGet Packages

**Phase 0 (IntegrationTesting):**
- Testcontainers.PostgreSql / Testcontainers.RabbitMq 4.17.0 (brings Docker.DotNet.Enhanced 4.x)
- xUnit 2.9.3
- Microsoft.Extensions.Logging 11.0.1

**Phase 1 (Infrastructure):**
- Npgsql 11.0.0
- RabbitMQ.Client 7.3.1
- Microsoft.Extensions.DependencyInjection 11.0.1

**Phase 2 (EventPublishing / DockerMonitoring):**
- CloudNative.CloudEvents 2.9.0
- CloudNative.CloudEvents.SystemTextJson 2.9.0
- Docker.DotNet.Enhanced 4.6.0 (the original Docker.DotNet is unmaintained)

**Phase 5 (CLI):**
- System.CommandLine 3.0.1 (`System.CommandLine.Hosting` is retired; the CLI's `CommandHost` builds a host per command; the Orchestrator starts and stops it)
- Serilog 4.4.2, Serilog.Extensions.Hosting 11.0.1

**Testing (all test projects):**
- xUnit 2.9.3 + xunit.runner.visualstudio 4.0.2
- FluentAssertions 7.2.0 (**do not upgrade to 8.x**: v8 requires a paid commercial license)
- Microsoft.NET.Test.Sdk 18.13.0

### Docker Infrastructure

Required containers (managed by parent project):

```bash
# Start infrastructure (from /workspace)
docker-compose -f scripts/infrastructure/docker-compose.yml up -d

# Services:
# - PostgreSQL: localhost:5432 (admin/admin)
# - RabbitMQ: localhost:5672 (admin/admin)
# - RabbitMQ Management: http://localhost:15672
```

**Note:** Integration tests use separate Testcontainers (not these). These are for manual testing.

## Relationship to Parent Project

### Parent Project Structure

```
/workspace/                           # Root of performance comparison project
├── CLAUDE.md                         # Parent project guidance (11 languages)
├── implementations/                  # 11 microservice implementations
│   ├── bun/                         # Bun + Prisma (port 8090)
│   ├── dotnet9/                     # .NET 9 JIT + EF Core (port 8092)
│   ├── dotnet9aot/                  # .NET 9 AOT + raw SQL (port 8093)
│   ├── go/                          # Go + GORM (port 8094)
│   ├── java21springboot/            # Spring Boot JVM (port 8097)
│   ├── python/                      # Python + SQLAlchemy (port 8099)
│   ├── rust/                        # Rust + Actix-web (port 8100)
│   └── ...                          # 4 more implementations
├── performance-tester/              # Original Python testing tools
│   ├── service-tester.py            # Performance test orchestrator
│   ├── compare_test_results.py      # Comparison reports
│   └── test-results/                # Test outputs
├── performance-tester-dotnet/       # THIS PROJECT (you are here)
│   ├── CLAUDE.md                    # This file
│   ├── README.md                    # Quick overview
│   ├── docs/                        # Comprehensive design docs
│   └── src/                         # .NET 11 implementation
└── scripts/                         # Build/test automation
    ├── infrastructure/              # Docker Compose, database setup
    └── tools/                       # Cross-language testing scripts
```

### How This Project Fits In

**Parent Project:** Tests 11 identical microservices across different languages/frameworks to compare performance.

**This Project:** Complete .NET performance testing suite (replaces Python tools):
1. **CLI** - `test` command (single service) and `compare` command (cross-service comparison)
2. **Orchestration** - 7-phase test workflow (setup, warmup, publish, consume, API load, reporting, teardown)
3. **Data collection slices** - Event publishing/consuming, process/Docker/system monitoring, API load testing
4. **Reporting** - JSON reports, PNG chart visualization (ScottPlot), Markdown comparison reports
5. **Integration testing infrastructure** - Shared Testcontainers lifecycle management

**Why Separate?**
- Parent CLAUDE.md focuses on 11-language comparison
- This CLAUDE.md focuses on .NET-specific development
- Keeps documentation focused and manageable
- Allows independent versioning

### When to Use Which CLAUDE.md?

**Use `/workspace/CLAUDE.md` when:**
- Working with any of the 11 microservice implementations
- Understanding overall performance comparison strategy
- Running cross-language tests
- Setting up infrastructure (Docker, databases)

**Use `/workspace/performance-tester-dotnet/CLAUDE.md` (this file) when:**
- Building/testing .NET infrastructure libraries
- Adding new slices (EventConsuming, ProcessMonitoring, etc.)
- Troubleshooting integration tests
- Understanding VSA architecture decisions

## Reference Documentation

### Design Documentation (docs/)

1. **[01.TESTING_STRATEGY.md](docs/01.TESTING_STRATEGY.md)** - Integration-first testing philosophy
2. **[02.INTEGRATION_TEST_DESIGN.md](docs/02.INTEGRATION_TEST_DESIGN.md)** - Test patterns and best practices
3. **[03.DOTNET_REWRITE_PLAN.md](docs/03.DOTNET_REWRITE_PLAN.md)** - Complete rewrite plan, architectural decisions
4. **[04.IMPLEMENTATION_ORDER_VSA.md](docs/04.IMPLEMENTATION_ORDER_VSA.md)** - Phase-by-phase implementation order

### Project-Specific Documentation

- **[README.md](README.md)** - Quick overview, build/test commands
- **[CODING_GUIDELINES.md](docs/coding-guidelines/CODING_GUIDELINES.md)** - Coding guidelines: the Coding Playbook baseline plus project rules
- **[Functional architecture plan](docs/plans/2026-12-16-functional-architecture-plan.md)** - Why the delegate/module style is being replaced, and the migration order

### External Resources

- **Testcontainers .NET:** https://dotnet.testcontainers.org/
- **Vertical Slice Architecture:** https://www.jimmybogard.com/vertical-slice-architecture/
- **CloudEvents Specification:** https://cloudevents.io/
- **RabbitMQ .NET Client:** https://www.rabbitmq.com/tutorials/tutorial-one-dotnet

## Contributing

### Before Making Changes

1. **Read relevant design docs** - Understand why decisions were made
2. **Check existing tests** - Follow established patterns
3. **Ensure Docker is running** - Required for integration tests
4. **Run tests first** - Verify baseline before changes

### Submitting Changes

1. **Zero warnings** - All projects must compile cleanly
2. **All tests passing** - Run `dotnet test` before committing
3. **Follow VSA principles** - Keep slices independent
4. **Add integration tests** - Cover new functionality
5. **Update documentation** - Keep READMEs and CLAUDE.md current

### Questions?

- Check design docs first (docs/)
- Review similar implementations (other slices)
- Look at integration tests (shows intended usage)
- Check parent CLAUDE.md for infrastructure setup

## Summary: What Makes This Project Different

### From Parent Project Perspective

**Parent project** focuses on:
- Comparing 11 language implementations
- Cross-language performance testing
- Infrastructure setup (Docker, databases)
- Build/test orchestration scripts

**This project** focuses on:
- .NET-specific development
- Integration testing best practices
- Reusable .NET libraries
- Modern .NET 11 patterns

### From Traditional .NET Project Perspective

**Traditional .NET project** uses:
- Layered architecture (Core → Infrastructure → Application)
- Central shared models
- Heavy use of interfaces for everything
- Unit tests with mocking

**This project** uses:
- Vertical Slice Architecture (independent slices)
- Producer-owned contracts (no shared models)
- Selective interfaces (only where needed)
- Integration-first testing (real dependencies)

**Why?**
- Better fit for performance testing domain
- Parallel development of slices
- Isolated testing per slice
- No coupling through shared layer

---

**Last Updated:** 2026-12-16
**Status:** All phases COMPLETE (Phases 0-5)
**Target Framework:** .NET 11.0
