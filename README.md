# Reference service: tech stack performance comparison

[![License](https://img.shields.io/badge/License-Apache%202.0-blue.svg)](LICENSE)

The same small microservice, written 19 times across 6 languages, frameworks and runtimes, and benchmarked under identical load. Each implementation uses its framework's defaults and idiomatic patterns, so the comparison shows how each stack performs out of the box, not how far it can be tuned.

## Quick start

It runs on Ubuntu or Debian (WSL included) and on macOS (Intel or Apple silicon), with Docker running: Docker Engine, or Docker Desktop on Windows and macOS. On macOS the setup needs the Xcode Command Line Tools (`xcode-select --install`; it opens their installer if they are missing) and nothing from Homebrew. The [devcontainer](.devcontainer/README.md) has everything installed, on x64 and arm64 hosts.

```bash
./run.sh
```

It installs every toolchain (through [mise](https://mise.jdx.dev), see below), verifies the installation, then builds and benchmarks every service with 20,000 events, a 120-second API load test and GraalVM native executables, and writes a comparison of the results. Results go to `test-results-<timestamp>/`, the log to `logs/run-all-setup-test.log`.

`run.sh` and the setup scripts install tools and edit `~/.bashrc` / `~/.zshrc` (on macOS `~/.zshrc`, and `~/.bash_profile` if there is one). To benchmark with tools you already have, see [Running the benchmark](#running-the-benchmark).

## Reference service specification

Each service:

1. On startup, declares the topic exchange `referenceservice.comparison`, its own queue, and the queue's binding to `instrument.status.changed`.
2. Consumes `instrument.status.changed` CloudEvents from that queue, with a prefetch of 50, acknowledging each message manually once it is stored.
3. Inserts one row per event into its own PostgreSQL database (`<service>_db`, created by `scripts/infrastructure/create-databases.sql`).
4. Publishes an `instrumentstatus.kpi.updated` event to the same exchange.
5. Serves `GET /kpi`: the latest stored row.

The rules every implementation follows to keep the comparison fair, and the allowed exceptions, are in [implementations/README.md](implementations/README.md).

## Implementations

| Stack | Runtime | Port | Folder |
|---|---|---|---|
| Bun + Prisma | Bun executable | 8090 | [`bun`](implementations/bun/) |
| .NET 7 | JIT | 8110 | [`dotnet7`](implementations/dotnet7/) |
| .NET 8 | JIT / Native AOT | 8108 / 8109 | [`dotnet8`](implementations/dotnet8/), [`dotnet8aot`](implementations/dotnet8aot/) |
| .NET 9 | JIT / Native AOT | 8092 / 8093 | [`dotnet9`](implementations/dotnet9/), [`dotnet9aot`](implementations/dotnet9aot/) |
| .NET 10 | JIT / Native AOT | 8104 / 8105 | [`dotnet10`](implementations/dotnet10/), [`dotnet10aot`](implementations/dotnet10aot/) |
| .NET 11 | JIT / Native AOT | 8106 / 8107 | [`dotnet11`](implementations/dotnet11/), [`dotnet11aot`](implementations/dotnet11aot/) |
| Go + GORM | Native | 8094 | [`go`](implementations/go/) |
| Java 21 Quarkus | GraalVM native | 8096 | [`java21quarkusgraal`](implementations/java21quarkusgraal/) |
| Java 21 Spring Boot | JVM | 8097 | [`java21springboot`](implementations/java21springboot/) |
| Java 21 Spring Boot | GraalVM native | 8098 | [`java21springbootgraal`](implementations/java21springbootgraal/) |
| Java 25 Quarkus | GraalVM native | 8103 | [`java25quarkusgraal`](implementations/java25quarkusgraal/) |
| Java 25 Spring Boot | JVM | 8101 | [`java25springboot`](implementations/java25springboot/) |
| Java 25 Spring Boot | GraalVM native | 8102 | [`java25springbootgraal`](implementations/java25springbootgraal/) |
| Python + SQLAlchemy | CPython | 8099 | [`python`](implementations/python/) |
| Rust + Actix Web + SeaORM | Native | 8100 | [`rust`](implementations/rust/) |

The .NET services use EF Core, except the Native AOT ones, which use raw SQL. The Java services use Hibernate. Shared event models live in `implementations/dotnet<v>.events`, `java21.events` and `java25.events`. Without `--native`, the GraalVM services run as JARs on the JVM.

## What the benchmark measures

The [performance tester](performance-tester-dotnet/README.md) runs each service through:

1. **Warmup:** 200 events and 10 API calls by default, not measured.
2. **Event test:** publishes N events as fast as RabbitMQ accepts them and waits until the service has published N `instrumentstatus.kpi.updated` events back. Reports publish and consume throughput.
3. **API test:** k6 calls `GET /kpi` for a set duration. Reports throughput, success rate and response times (average, p95, p99).

Throughout, it samples the service process (CPU, memory, threads), the PostgreSQL and RabbitMQ containers, and the machine. Each run writes a JSON report, per-metric JSON files and a chart; `compare` turns a folder of runs into one Markdown table.

It does not measure tuned production configurations, batching, caching, connection-pool tuning or horizontal scaling.

## Running the benchmark

Tools are pinned in `.mise.toml`. Run them through mise (`mise exec -- <tool>`) or activate it in your shell.

```bash
mise run infra-up                                                       # PostgreSQL and RabbitMQ
./scripts/tools/build/test-all-builds.sh                                # does every service compile?
./scripts/tools/testing/run-all-tests.sh --events 100 --duration 5s     # build and benchmark every service
```

`run-all-tests.sh --help` lists its options (events, API duration, workers, `--native`, results folder) and every service with its port. It starts the infrastructure, creates missing databases, and deletes and recreates the RabbitMQ vhost `/` before it starts. Results go to `performance-tester-dotnet/test-results/` by default.

To benchmark one running service, from `performance-tester-dotnet/`:

```bash
dotnet run --project src/PerformanceTester.Cli -- test --port 8094 --database go_db --events 1000 --api-duration 30s
```

On macOS, outside a container:

- GraalVM for JDK 25 has no build for Intel Macs: there the three Java 25 services are skipped, with a warning at the start and the end of `run-all-tests.sh`, `test-all-builds.sh` and `verify-environment.sh`. The devcontainer runs them.
- The tester measures the machine through the Mach host statistics instead of `/proc`, and the reports list no disks. PostgreSQL and RabbitMQ run in Docker Desktop's virtual machine, so their container metrics are that machine's, as on Windows.

For official, comparable results and how to submit them, see [results/README.md](results/README.md).

## Repository layout

| Path | What |
|---|---|
| `implementations/` | The services and their shared event libraries. |
| `performance-tester-dotnet/` | The benchmark tool. |
| `scripts/infrastructure/` | `docker-compose.yml` (PostgreSQL, RabbitMQ), `create-databases.sql`, and `setup/` (install, verify and uninstall the toolchains). |
| `scripts/tools/` | `build/test-all-builds.sh`, `build/clean-binaries.sh`, `testing/run-all-tests.sh`. |
| `run.sh` | Setup, verification and the full benchmark in one command. |
| `test.http` | Requests to every service's `GET /kpi`. |
| `.devcontainer/` | A development container with every toolchain installed ([README](.devcontainer/README.md)). |

The toolchains take several GB under `~/.local/share/mise`, and the built services (native images, Rust's `target/`) several more. `./scripts/tools/build/clean-binaries.sh` removes the build output.

## Adding an implementation

Follow the [specification](#reference-service-specification) and [the rules](implementations/README.md), document any deviation in the service's README, give it an unused port, database and queue, and add it to `create-databases.sql`, `run-all-tests.sh`, `test-all-builds.sh`, `clean-binaries.sh` and the table above.

## License

Apache License 2.0: see [LICENSE](LICENSE).
