# Performance tester

The .NET tool that benchmarks a running reference service: it publishes events to RabbitMQ, waits until the service has consumed them, load-tests its `GET /kpi` and `POST /instrument-status` with k6, samples the service process, the PostgreSQL and RabbitMQ containers and the machine meanwhile, and writes a report. Its `compare` command turns a folder of reports into one Markdown comparison.

How to run it, its options and its environment variables: [the CLI's README](src/PerformanceTester.Cli/README.md).

## Projects

Each slice is a project under `src/`, with a README and a `how-it-works.html` page; the kernel and the tools have a README. The pages are [published together](https://joancomasfdz.github.io/reference-service-techstack-comparison/).

| Project | Role |
|---|---|
| [Cli](src/PerformanceTester.Cli/README.md) | The `performance-tester` executable: the `test` and `compare` commands. |
| [Orchestration](src/PerformanceTester.Orchestration/README.md) | Runs one test: Setup, Warmup, EventTest, ApiTest, WriteApiTest, Teardown, Reporting. |
| [Setup](src/PerformanceTester.Setup/README.md) | Finds the service's process by port, clears its database and RabbitMQ. |
| [Infrastructure](src/PerformanceTester.Infrastructure/README.md) | The shared kernel, with no packages: value objects shared by the slices, `CommandRunner`, `ControlCharacters`. |
| [EventPublishing](src/PerformanceTester.EventPublishing/README.md) | Publishes the test's events, as the service's profile describes them. |
| [EventConsuming](src/PerformanceTester.EventConsuming/README.md) | Counts the events the service publishes back, and their throughput. |
| [ApiLoadTesting](src/PerformanceTester.ApiLoadTesting/README.md) | Runs k6 against the profile's read or write API (`GET /kpi` and `POST /instrument-status` for the reference services). |
| [ProcessMonitoring](src/PerformanceTester.ProcessMonitoring/README.md) | Samples the service process's CPU, memory and threads. |
| [DockerMonitoring](src/PerformanceTester.DockerMonitoring/README.md) | Samples the PostgreSQL and RabbitMQ containers. |
| [SystemMonitoring](src/PerformanceTester.SystemMonitoring/README.md) | Samples the machine's CPU and memory. |
| [Reporting](src/PerformanceTester.Reporting/README.md) | Writes the report files and chart, and the comparison. |
| [Functional](src/PerformanceTester.Functional/README.md) | `Result<TSuccess, TFailure>`, `Option<T>` and their combinators. |
| `Analyzers` | PT0001, PT0002 and PT0003, the project's own analyzers ([README](src/PerformanceTester.Analyzers/README.md)). |
| `IntegrationTesting`, `Testing` | Shared test helpers ([IntegrationTesting](src/PerformanceTester.IntegrationTesting/README.md), [Testing](src/PerformanceTester.Testing/README.md)). |

Every slice has a `.Tests` project for its pure code and, except the CLI, an `.IntegrationTests` project; the CLI has `Cli.E2E`. `Architecture.Tests` and `Analyzers.Tests` test the source tree and the analyzers.

## Build and test

Run from this folder, with the solution path: there is no solution file here.

```bash
dotnet build src/PerformanceTester.sln
dotnet test src/PerformanceTester.sln
dotnet format src/PerformanceTester.sln --verify-no-changes
```

You need:

- the .NET 11 SDK (pinned by `global.json`);
- Docker running, for the integration and E2E tests (Testcontainers starts PostgreSQL and RabbitMQ);
- `k6` on `PATH`, for the ApiLoadTesting and Orchestration integration tests and the E2E tests; `lsof` (or `ss`) on Linux, for service discovery.

The build treats every warning as an error. CI (`.github/workflows/performance-tester-dotnet.yml`) runs the format check, the build and the tests of the projects a change affects.

## Docs

- [Coding guidelines](docs/coding-guidelines/CODING_GUIDELINES.md): the baseline, the architecture, the project rules and the testing rules.
- [Testing rules](docs/coding-guidelines/testing-rules.md): how the tests are written and run.
