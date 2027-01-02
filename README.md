<h1 align="center">Reference service: tech stack performance comparison</h1>

<p align="center">
  The same small event-driven microservice, written 32 times in 6 languages, and benchmarked on the same work, as a baseline.
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: Apache 2.0" src="https://img.shields.io/badge/license-Apache%202.0-blue"></a>
  <a href="https://github.com/JoanComasFdz/reference-service-techstack-comparison/actions/workflows/performance-tester-dotnet.yml"><img alt="performance-tester-dotnet build" src="https://github.com/JoanComasFdz/reference-service-techstack-comparison/actions/workflows/performance-tester-dotnet.yml/badge.svg?branch=main"></a>
  <a href="#implementations"><img alt="32 implementations" src="https://img.shields.io/badge/implementations-32-informational"></a>
  <a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/"><img alt="How the tester works" src="https://img.shields.io/badge/docs-how%20the%20tester%20works-8A63D2"></a>
</p>

Each implementation uses its framework's defaults and idiomatic patterns, so the comparison shows how each stack performs out of the box, not how far it can be tuned.

## What this comparison is for

**A baseline, not a race.** Every stack does the same real-world work on its framework's defaults: the service consumes events one at a time and stores each one, and one client calls its API, waiting for each answer before sending the next. The comparison shows what each stack delivers and what it costs before anyone tunes it, so developers and architects can weigh the trade-offs:

- **Speed:** events processed per second, and API calls per second (with one client, one divided by how long a call takes).
- **CPU:** the CPU time each event and each call costs.
- **Memory:** the service's RAM.
- **Warmup:** how long the service needs to reach its full speed. A JIT runtime starts slower, which matters when the work comes in short bursts.

No stack wins every measure: the comparison shows what you give up for what you get. It does not measure how much load a stack can take, how far it can be tuned, or how it behaves with many clients or parallel processing. Where a stack can't follow the common setup, its README records the deviation; Bun, for example, can't separate prefetch from parallelism, so it runs with [prefetch 1](implementations/bun/README.md#deviations).

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/architecture-dark.svg">
  <img alt="The performance tester publishes N instrument.status.changed events to RabbitMQ, which delivers them to the reference service with a prefetch of 50; the service inserts one row per event into PostgreSQL and publishes N instrumentstatus.kpi.updated events, which the tester counts. The tester also runs k6, which calls GET /kpi on the service." src="docs/images/architecture-light.svg">
</picture>

### What happens in a run

![An animated diagram of one run in six steps: set up (find the service by its port, clear the database and the queues), warm up (events, then API calls from the tester), event test (events through RabbitMQ, one row each in PostgreSQL, KPI events counted, CPU and RAM sampled), read API test (k6 calls GET /kpi), write API test (k6 calls POST /instrument-status), and report](docs/images/benchmark-run/benchmark-run.svg)

1. **Set up:** the [tester](performance-tester-dotnet/README.md) finds the service by its port and clears the database and the queues.
2. **Warm up:** events, then API calls, until the service runs at full speed ([why](docs/jit-warmup-sizing.md)). Not measured.
3. **Event test:** the service stores each event and publishes a KPI event; the tester counts them and samples CPU and RAM.
4. **Read API test:** [k6](https://github.com/grafana/k6) calls `GET /kpi`.
5. **Write API test:** [k6](https://github.com/grafana/k6) calls `POST /instrument-status`.
6. **Report:** the tester writes the JSON report and a chart.

During steps 3 to 5 the tester also samples PostgreSQL, RabbitMQ and the machine. `compare` turns a folder of reports into one comparison, and ranks only runs made with the same settings on the same machine.

### How the tester works

Each part of the tester has an animated, interactive page: [all of them](https://joancomasfdz.github.io/reference-service-techstack-comparison/), or
[Cli](https://joancomasfdz.github.io/reference-service-techstack-comparison/Cli/),
[Orchestration](https://joancomasfdz.github.io/reference-service-techstack-comparison/Orchestration/),
[Setup](https://joancomasfdz.github.io/reference-service-techstack-comparison/Setup/),
[EventPublishing](https://joancomasfdz.github.io/reference-service-techstack-comparison/EventPublishing/),
[EventConsuming](https://joancomasfdz.github.io/reference-service-techstack-comparison/EventConsuming/),
[ApiLoadTesting](https://joancomasfdz.github.io/reference-service-techstack-comparison/ApiLoadTesting/),
[ProcessMonitoring](https://joancomasfdz.github.io/reference-service-techstack-comparison/ProcessMonitoring/),
[DockerMonitoring](https://joancomasfdz.github.io/reference-service-techstack-comparison/DockerMonitoring/),
[SystemMonitoring](https://joancomasfdz.github.io/reference-service-techstack-comparison/SystemMonitoring/),
[Reporting](https://joancomasfdz.github.io/reference-service-techstack-comparison/Reporting/).
Orchestration's page follows one test from setup to report:

<a href="https://joancomasfdz.github.io/reference-service-techstack-comparison/Orchestration/"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="performance-tester-dotnet/src/PerformanceTester.Orchestration/how-it-works-preview-dark.webp">
  <img alt="The big picture of Orchestration, from its how-it-works page" src="performance-tester-dotnet/src/PerformanceTester.Orchestration/how-it-works-preview-light.webp">
</picture></a>

## Quick start

With Docker running:

```bash
git clone https://github.com/JoanComasFdz/reference-service-techstack-comparison.git && cd reference-service-techstack-comparison && ./run.sh
```

It installs every toolchain (through [mise](https://mise.jdx.dev)), verifies the installation, then builds and benchmarks every service with 20,000 events, a 120-second API test and GraalVM native executables, and writes a comparison of the results. Results go to `test-results-<timestamp>/`, the log to `logs/run-all-setup-test.log`. While mise installs the tools, the console shows one line per tool; `./run.sh --mise-output steps` shows each install step instead (one tool at a time), and `full` shows mise's own progress block.

`run.sh` and the setup scripts install tools and edit `~/.bashrc` / `~/.zshrc`. To benchmark with tools you already have, see [Running the benchmark](#running-the-benchmark).

## Implementations

| Language | Stack | Runtime | Port | Folder |
|---|---|---|---|---|
| <img alt="TypeScript" src="https://img.shields.io/badge/TypeScript-Bun-f9f1e1?logo=bun&logoColor=black"> | Bun + Prisma | Bun executable | 8090 | [`bun`](implementations/bun/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 7 | JIT | 8110 | [`dotnet7`](implementations/dotnet7/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 7 + Dapper | JIT | 8115 | [`dotnet7dapper`](implementations/dotnet7dapper/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 8 | JIT / Native AOT | 8108 / 8109 | [`dotnet8`](implementations/dotnet8/), [`dotnet8aot`](implementations/dotnet8aot/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 8 + Dapper | JIT / Native AOT | 8116 / 8117 | [`dotnet8dapper`](implementations/dotnet8dapper/), [`dotnet8aotdapper`](implementations/dotnet8aotdapper/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 9 | JIT / Native AOT | 8092 / 8093 | [`dotnet9`](implementations/dotnet9/), [`dotnet9aot`](implementations/dotnet9aot/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 9 + Dapper | JIT / Native AOT | 8118 / 8119 | [`dotnet9dapper`](implementations/dotnet9dapper/), [`dotnet9aotdapper`](implementations/dotnet9aotdapper/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 10 | JIT / Native AOT | 8104 / 8105 | [`dotnet10`](implementations/dotnet10/), [`dotnet10aot`](implementations/dotnet10aot/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 10 + Dapper | JIT / Native AOT | 8111 / 8112 | [`dotnet10dapper`](implementations/dotnet10dapper/), [`dotnet10aotdapper`](implementations/dotnet10aotdapper/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 11 | JIT / Native AOT | 8106 / 8107 | [`dotnet11`](implementations/dotnet11/), [`dotnet11aot`](implementations/dotnet11aot/) |
| <img alt="C#" src="https://img.shields.io/badge/C%23-.NET-512BD4?logo=dotnet&logoColor=white"> | .NET 11 + Dapper | JIT / Native AOT | 8120 / 8121 | [`dotnet11dapper`](implementations/dotnet11dapper/), [`dotnet11aotdapper`](implementations/dotnet11aotdapper/) |
| <img alt="Go" src="https://img.shields.io/badge/Go-00ADD8?logo=go&logoColor=white"> | Go + GORM | Native | 8094 | [`go`](implementations/go/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 21 Quarkus | GraalVM native | 8096 | [`java21quarkusgraal`](implementations/java21quarkusgraal/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 21 Spring Boot | JVM / GraalVM native | 8097 / 8098 | [`java21springboot`](implementations/java21springboot/), [`java21springbootgraal`](implementations/java21springbootgraal/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 21 Spring Boot + jOOQ | JVM / GraalVM native | 8122 / 8123 | [`java21springbootjooq`](implementations/java21springbootjooq/), [`java21springbootgraaljooq`](implementations/java21springbootgraaljooq/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 25 Quarkus | GraalVM native | 8103 | [`java25quarkusgraal`](implementations/java25quarkusgraal/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 25 Spring Boot | JVM / GraalVM native | 8101 / 8102 | [`java25springboot`](implementations/java25springboot/), [`java25springbootgraal`](implementations/java25springbootgraal/) |
| <img alt="Java" src="https://img.shields.io/badge/Java-ED8B00?logo=openjdk&logoColor=white"> | Java 25 Spring Boot + jOOQ | JVM / GraalVM native | 8113 / 8114 | [`java25springbootjooq`](implementations/java25springbootjooq/), [`java25springbootgraaljooq`](implementations/java25springbootgraaljooq/) |
| <img alt="Python" src="https://img.shields.io/badge/Python-3776AB?logo=python&logoColor=white"> | Python + SQLAlchemy | CPython | 8099 | [`python`](implementations/python/) |
| <img alt="Rust" src="https://img.shields.io/badge/Rust-B7410E?logo=rust&logoColor=white"> | Rust + Actix Web + SeaORM | Native | 8100 | [`rust`](implementations/rust/) |

The .NET services use EF Core, except the Native AOT ones, which use raw SQL because Microsoft marks [EF Core's Native AOT support as experimental](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries), and the Dapper ones. The Java services use Hibernate, except the jOOQ ones. Each Dapper and jOOQ service is a twin of the .NET or Spring Boot service of the same version and runtime, and differs from it only in data access. Shared event models live in `implementations/dotnet.events` (one library for every .NET version), `java21.events` and `java25.events`. Without `--native`, the GraalVM services run as JARs on the JVM.

## Results

[`results/`](results/) holds one early run, from 18 December 2026, made before the tester fixes merged since then; the next full run is the first to quote. [results/README.md](results/README.md) says how to run an official benchmark and submit one.

A comparison is a Markdown report, `test-report-<timestamp>-summary.md`: what it compares, the test machine, the runs and their runtime, an at-a-glance table that puts each service's speed, CPU, memory and warmup side by side with the place it took on each, tables that rank every complete run (event, API and write API throughput, warmup time, the service's CPU and memory) with medals for the top three places (runs whose averages are within each other's noise share a medal; a run whose API test was aborted is flagged and gets none), the machine's CPU and memory as unranked context, and the best run on each measure. [The comparison](performance-tester-dotnet/src/PerformanceTester.Reporting/README.md#the-comparison) describes it in full.

Each run also draws a chart of everything it sampled:

<details>
<summary>A run's chart: an example from the tester's test data, not a benchmark result</summary>

<br>

The .NET 9 service, 1,000 events and a 5-second API test, on a development machine under WSL2. Throughput, then CPU and memory of the service, RabbitMQ, PostgreSQL and the machine.

<img alt="Chart of one test run: throughput, then CPU and memory of the service, RabbitMQ, PostgreSQL and the machine" src="docs/images/test-report-chart.png" width="720">

</details>

## Reference service specification

Each service:

1. On startup, declares the topic exchange `referenceservice.comparison`, its own queue, and the queue's binding to `instrument.status.changed`.
2. Consumes `instrument.status.changed` CloudEvents from that queue, with a prefetch of 50, acknowledging each message manually once it is stored.
3. Inserts one row per event into its own PostgreSQL database (`<service>_db`, created by `scripts/infrastructure/create-databases.sql`).
4. Publishes an `instrumentstatus.kpi.updated` event to the same exchange.
5. Serves `GET /kpi`: the latest stored row, or 404 when there is none.
6. Serves `POST /instrument-status`: stores the posted `instrument.status.changed` CloudEvent and returns `201` with the new row's id, or 400 when it is invalid.

The rules every implementation follows to keep the comparison fair, and the allowed exceptions, are in [implementations/README.md](implementations/README.md).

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

Every option of `test` and `compare` is in [the CLI's README](performance-tester-dotnet/src/PerformanceTester.Cli/README.md). For official, comparable results and how to submit them, see [results/README.md](results/README.md).

<details>
<summary><b>Repository layout</b></summary>

<br>

| Path | What |
|---|---|
| `implementations/` | The services and their shared event libraries. |
| `performance-tester-dotnet/` | The benchmark tool. |
| `scripts/infrastructure/` | `docker-compose.yml` (PostgreSQL, RabbitMQ), `create-databases.sql`, and `setup/` (install, verify and uninstall the toolchains). |
| `scripts/tools/` | `build/test-all-builds.sh`, `build/clean-binaries.sh`, `testing/run-all-tests.sh`, and `docs/` (the how-it-works site and previews). |
| `run.sh` | Setup, verification and the full benchmark in one command. |
| `test.http` | Requests to every service's `GET /kpi`. |
| `.devcontainer/` | A development container with every toolchain installed ([README](.devcontainer/README.md)). |

The toolchains take several GB under `~/.local/share/mise`, and the built services (native images, Rust's `target/`) several more. `./scripts/tools/build/clean-binaries.sh` removes the build output.

</details>

<details>
<summary><b>Adding an implementation</b></summary>

<br>

Follow the [specification](#reference-service-specification), [the rules](implementations/README.md) and the steps in [`.claude/skills/add-implementation/SKILL.md`](.claude/skills/add-implementation/SKILL.md), which list every file a new service is added to.

</details>

## License

Apache License 2.0: see [LICENSE](LICENSE).
