# Testing

How the performance tester is tested. The rules for test code are in [testing-rules.md](coding-guidelines/testing-rules.md); the commands are in [the tester's README](../README.md#build-and-test).

## What gets which test

- **Pure code gets unit tests** in `PerformanceTester.<Slice>.Tests`: values in, values out, no fakes and no mocking library. Trivial value objects (a range or emptiness check) get none.
- **Shell code gets integration tests** in `PerformanceTester.<Slice>.IntegrationTests`, against real PostgreSQL and RabbitMQ. Tests go through the slice's public API, registered with its `AddXxx()` method, as a consumer would.
- **The CLI gets end-to-end tests** in `PerformanceTester.Cli.E2E`: the real executable against a fake reference service. Their rules are in [E2E-TEST-CODE-RULES.md](../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md).
- **CI also runs the tester against a real service**: `.github/scripts/test-against-go-service.sh` starts the docker-compose infrastructure and the Go service, runs a short test (200 events, a fixed warmup, 2 s per API test) and checks the report against the rows the service logged (`check_real_service_run.py`, with its unit tests next to it). It runs locally too, from the repository root, once the CLI is built in Release.
- **`PerformanceTester.Analyzers.Tests`** has one test per shape PT0001, PT0002 and PT0003 report or let through; **`PerformanceTester.Architecture.Tests`** checks the source tree (see [project-rules.md](coding-guidelines/project-rules.md#what-the-build-checks)).

Test every behaviour of the public API, the expected failures included. There is no coverage target, and a flaky test is fixed, never retried.

`InternalsVisibleTo` is allowed only towards a slice's own unit-test project, to test pure code that is `internal`. An integration test uses public types only. Two grants break this today. SystemMonitoring's to its integration tests lets them drive the internal `PowerShellSession` against a real PowerShell; Orchestration's to `PerformanceTester.Reporting.IntegrationTests` lets them build a report's summary. No production assembly gets one.

## Integration test infrastructure

`PerformanceTester.IntegrationTesting` is shared by every integration test project:

| Type | Role |
|---|---|
| `ContainerManager` | Starts one PostgreSQL and one RabbitMQ container (Testcontainers) on first use and waits until both answer. They are never stopped, and are reused by every test of the run and by later runs: fixed ports (PostgreSQL 20000, RabbitMQ 20001, its management API 20002) and named volumes, so data survives between runs. A port clash with something else on 20000-20002 is the likely failure. |
| `IntegrationTestBase<TSystem>` | xUnit base class for tests that need no containers: before each test, creates a fresh `TSystem`; after it, disposes the system. |
| `ContainerIntegrationTestBase<TSystem>` | The same for tests that use PostgreSQL or RabbitMQ: also makes sure the containers run before each test. |
| `System` | The test's entry point: the `OS` helper to set up and inspect the outside world. |
| `ContainerSystem` | A `System` that adds the `PostgreSQL` and `RabbitMQ` helpers. |
| `VhostIsolatedSystem` | A `ContainerSystem` that gives each test its own RabbitMQ vhost, created before and deleted after the test. |
| `FakeReferenceService` (`Fakes/`) | The one fake reference service, run inside the test process, used by the ApiLoadTesting and Orchestration integration tests and the E2E tests. It serves `/health`, reads and writes on a free port and, given a RabbitMQ connection string, answers each event with one KPI event; given PostgreSQL, it stores a row per event and write. Like a real service, a read answers 404 until it has stored something (`HasStoredAnEvent` starts it with one). Its methods say how it misbehaves (`FailsEveryApiCall`, `AnswersOnlyTheFirstEvents`, `PublishesEveryNthAnswerTwice`, `StartsSlowly`, `DiesAfterEvents`, ...), and some give a known answer (`TakesLongerEveryNthRead`: a known share of slow reads, so P95 and P99 must fall on known sides of them; `BurnsCpuPerEvent`: a known CPU time per event, for the CPU per event the report ranks); `IsRunningAsync` starts it, `DiesAsync` stops it like a crashed process. It counts what it served (`EventsReceived`, `AnswersPublished`, `Answered` with times, `ReadsReceived`, `ReadsFailed`, `WritesConfirmed`), so a test can check the tester's figures against known values. |
| `ProgressRecorder<T>` (`Progress/`) | Records a slice's progress reports, so a test can wait for a condition over them. |
| `Logging/` | `TestHosts.CreateBuilder(output)` is the host builder a facade starts from: no default providers, and the logs of the code under test, from Debug up, in the test's output. `AddXunitOutput(output)` adds that output to any logging builder. |

Each integration test project adds, in its `Infrastructure/` folder:

- an `IntegrationTest` base class deriving from `ContainerIntegrationTestBase<XxxSystem>` when the tests use PostgreSQL or RabbitMQ (DockerMonitoring, EventConsuming, EventPublishing, Orchestration, Setup), otherwise from `IntegrationTestBase<XxxSystem>` (ApiLoadTesting, ProcessMonitoring, Reporting, SystemMonitoring), so no containers start;
- an `XxxSystem` deriving from `ContainerSystem` or `VhostIsolatedSystem`, or from `System` when no containers are needed, that builds a host with the slice's `AddXxx()` and exposes the slice's public class, for example `System.EventConsuming.Consumer`;
- `XxxAssertions`: `JoanComasFdz.AssertingThat` extensions;
- static query classes (`XxxProgressQueries`) with the pure conditions tests wait on.

A test project never references another test project. A test that needs another slice (EventConsuming's tests publish with EventPublishing) references that slice's production project and registers it in its own system.

## Assertions

Assertions are `JoanComasFdz.AssertingThat` extensions, or xUnit's `Assert` inside them and in unit tests. Don't add FluentAssertions.

Extend the object under test, not the values it returns. The extension calls the helpers itself:

```csharp
public static async Task DatabaseTableHasRows(
    this AssertingThat<PostgreSQL> assertingThat,
    string dbName,
    string tableName)
{
    var rowCount = await assertingThat.InstanceToAssert.GetTotalRowCountAsync(dbName, tableName);
    Assert.True(rowCount > 0);
}

await Asserting.That(System.PostgreSQL).DatabaseTableHasRows(dbName, "test_table");
```

not `Asserting.That(rowCount).HasRows()`. The same goes for a slice (`Asserting.That(System.EventConsuming.Consumer).HasValidThroughputSamples()`), for the task of a call that returns a `Result` (`await Asserting.That(tracking).Succeeds()`) and for a `ProgressRecorder<T>`.

## Isolation

- Containers are shared; what a test creates is its own: a queue named with a new GUID, its own vhost (`VhostIsolatedSystem`), or a database or table it sets up first.
- A test never relies on a clean start: it sets up what it needs first. What only that test uses is deleted after it (its vhost in `VhostIsolatedSystem`, the E2E tests' folder in `BaseE2E.DisposeAsync`, Reporting's temporary folders); data in the shared containers stays for inspection.
- Each test gets a new `System`, so a new host and DI container.
- Each project's `xunit.runner.json` sets `maxParallelThreads` to 1, so its tests run one at a time; no extra collection is needed to serialise tests that clear every queue.
- Tests that check a known CPU load (a child process keeping one core busy, or the fake reference service burning a known CPU time per event, `BurnsCpuPerEvent`) carry `[Trait("Category", "KnownLoad")]`: they hold only while nothing else competes for the cores (other test assemblies starting at the same moment are enough to fail them), so CI runs their projects alone after the others, one at a time, and so should you when the whole suite fails them: `dotnet test src/PerformanceTester.ProcessMonitoring.IntegrationTests --filter "Category=KnownLoad"`, then the same for `src/PerformanceTester.Orchestration.IntegrationTests`.

## Golden files

`PerformanceTester.Reporting.IntegrationTests/GoldenFiles/` holds the exact files a fixed run (`one-run/`, its JSON report) and a fixed comparison of three runs (`three-runs/`, the Markdown summary) must produce, built from `Builders/GoldenReports.cs`. `ReportGeneratorTests` and `ComparisonReportGeneratorTests` write them again and compare the text whole: every field, its name, order, rounding and format. Line endings, and the comparison's generation time and .NET version, are normalised first (`Infrastructure/GoldenFiles.cs`). Next to them, `LegacyReports/one-run/` keeps the same run as the eight files the tester wrote before a report was one file (as the runs in `results/`); `TestReportLoaderTests` reads it back whole, so old results stay comparable. Never update it: it is the old format.

A change to a report's format fails these tests with a diff. To accept it, run them with `UPDATE_GOLDEN_FILES=1`, which writes the new output over `GoldenFiles/`, and review that diff in the PR:

```bash
UPDATE_GOLDEN_FILES=1 dotnet test src/PerformanceTester.Reporting.IntegrationTests --filter "FullyQualifiedName~Golden"
```

The format started as a main file and seven supplementary files; readers of it ignore fields they don't know. The .NET tester added `results.phase0_warmup`, `was_aborted` and `abort_reason`, the measured response times, `elapsed_seconds` in the metrics samples and `….write-api-throughput.json`, then (Dec 2026) wrote the whole `TestReport` as one file, samples included and without the summaries the comparison computes anyway. After deleting or renaming a golden file, rebuild the test project from clean (or delete its `bin/…/GoldenFiles/`): the build copies the folder but doesn't remove files from the copy.

The fixture's values are already rounded as the files keep them, so the report `TestReportLoader` reads back equals the one written, field by field (`TestReportLoaderTests`, and `ReportFilesTests` in `PerformanceTester.Reporting.Tests`): round-trip tests compare whole records with `Assert.Equivalent(..., strict: true)`, not a few chosen fields.

## Naming

- Test classes are named after the type they test: `EventConsumerTests` for `EventConsumer`, in the folder that mirrors the type's (checked by `PerformanceTester.Architecture.Tests`).
- Test methods are `Situation_Outcome`, as [Chapter 4 of the Coding Playbook](https://github.com/JoanComasFdz/coding-playbook/blob/main/book/chapter4/02-readable-tests.md#a-test-name-states-a-fact) names them: both parts always, the outcome in the third person, no `Should`, `When` or `Given`.
  - A test of a function (`*.Tests`) sits in a nested class named after the function, and names the rule: `SamplerTests+Decide.StartingAndExited_StopsAndReportsExitedWithNoSamples`. Tests of data or properties stay in the outer class.
  - A test of a component (`*.IntegrationTests`) names what the caller of its API sees, in a class named after the component: `EventConsumerTests.TrackingWhenNoEventsArrive_FailsWithTheInactivityTimeout`.
  - A scenario (`PerformanceTester.Cli.E2E`) is a product test, so its name turns around: what the user achieves, then the situation (`UserIsToldTheRunFailed_OnAPortNoServiceListensOn`). Its [rules](../src/PerformanceTester.Cli.E2E/E2E-TEST-CODE-RULES.md) say the rest, and `ScenarioShapeTests` checks the two parts.
- A test helper is `async` only when it does I/O.
