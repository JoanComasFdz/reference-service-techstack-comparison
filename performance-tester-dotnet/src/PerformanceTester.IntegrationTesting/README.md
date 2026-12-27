# IntegrationTesting

The shared infrastructure of the component tests and the E2E tests. How tests are written is in [the testing rules](../../docs/coding-guidelines/testing-rules.md); this is what they run on.

## Types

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

## What each integration test project adds

In its `Infrastructure/` folder:

- an `IntegrationTest` base class deriving from `ContainerIntegrationTestBase<XxxSystem>` when the tests use PostgreSQL or RabbitMQ (DockerMonitoring, EventConsuming, EventPublishing, Orchestration, Setup), otherwise from `IntegrationTestBase<XxxSystem>` (ApiLoadTesting, ProcessMonitoring, Reporting, SystemMonitoring), so no containers start;
- an `XxxSystem` deriving from `ContainerSystem` or `VhostIsolatedSystem`, or from `System` when no containers are needed, that builds a host with the slice's `AddXxx()` and exposes the slice's public class, for example `System.EventConsuming.Consumer`;
- `XxxAssertions`: `JoanComasFdz.AssertingThat` extensions;
- static query classes (`XxxProgressQueries`) with the pure conditions tests wait on.
