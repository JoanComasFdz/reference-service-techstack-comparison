# Implementations

Every service implements the [reference service specification](../README.md#reference-service-specification). Each folder's README covers what is specific to that service; the `*.events` folders are shared event libraries.

## Rules for every service

The services must stay comparable. A change to one service's behaviour or configuration applies to all of them, or is recorded as a deviation in that service's README, under its `## Deviations` heading (which says None when there is none). CI checks that every service has one (`.github/scripts/check_service_readmes.py`).

- Use the framework's defaults and idiomatic patterns: no tuning, no batching (one message, one `INSERT`), no caching.
- No explicit transactions in the code: one `INSERT` is atomic on its own. Where the framework wraps a write in a transaction by default (GORM, Spring Data's `save()`), that default stays; [what each service sends](#what-each-service-sends) shows which do. The exceptions in the code are Python, where SQLAlchemy needs `commit()` / `rollback()`, and Quarkus, where Panache's `persist` needs `@Transactional`.
- Declare the exchange `referenceservice.comparison` as `topic`, durable and not auto-deleted, exactly as the tester does (`ReferenceServiceExchange` in `performance-tester-dotnet/src/PerformanceTester.Infrastructure/Messaging/`). RabbitMQ refuses a second declaration with other settings, so a service that differs fails its run.
- RabbitMQ prefetch 50, so the broker is not the bottleneck. Each service still processes one message at a time: prefetch only keeps the next ones ready. The exception is Bun (1): amqplib runs every prefetched message's callback at once.
- Acknowledge each message manually, after its row is stored.
- Publish the `instrumentstatus.kpi.updated` event as a transient message (not persistent) with content type `application/json`, and don't wait for a publisher confirm.
- `POST /instrument-status` validates the event, stores it with the same single `INSERT`, and publishes nothing; it answers `201` with `{"id": n}`, or `400` for malformed JSON or an empty or missing `deviceId`, `previousStatus` or `currentStatus`.
- Read every connection setting from environment variables, with defaults that match `scripts/infrastructure/docker-compose.yml` (user and password `admin`, host `localhost`), and list them in the service's `.env.example`. Use the names the framework expects (`Postgres__Host` in .NET, `DB_HOST` in Go, `DATABASE_URL` in Rust).
- Have a `performance-profile.yaml`: the events and APIs the tester uses (the reference ones, the same in every profile) and a `service` section that says how to build and start the service and which of its environment variables point it at the tester's PostgreSQL, RabbitMQ and port. The tester creates the database, builds and starts the service, measures it and stops it (`run-all-tests.sh` calls it once per profile). A GraalVM service also has a `performance-profile-native.yaml`, which builds the native executable (`run-all-tests.sh --native`). The format is in the tester's README (`performance-tester-dotnet/src/PerformanceTester.Cli/README.md`).
- The Native AOT services (`dotnet<v>aot`) use raw SQL through `NpgsqlDataSource` and source-generated JSON, because Microsoft marks EF Core's Native AOT support as [experimental and not recommended for production](https://learn.microsoft.com/en-us/ef/core/performance/nativeaot-and-precompiled-queries). Their Dapper twins (`dotnet<v>aotdapper`) use Dapper over the same `NpgsqlDataSource`, made AOT-safe by Dapper.AOT's source generator.
- Log at INFO: one line per stored event, whether it came from RabbitMQ or `POST /instrument-status` (`Saved instrument status to database with ID: …`), nothing else per HTTP request, and no SQL statements. Where a framework logs more by default, that log is switched off (SeaORM's statement log in Rust, uvicorn's access log in Python).
- Builds have no warnings.

These rules are for a fair comparison, not for production: a real service that writes to a database and publishes a message would need an outbox or a transaction around both.

## What each service sends

Measured on 22 and 23 December 2026 (the Dapper and jOOQ services on 2 January 2027) with PostgreSQL's `log_statement=all`, after a warm-up, one operation of each kind. Services of the same family that weren't run (other .NET versions, Java 25) send the same, from the same code.

| Service | Per event and per `POST /instrument-status` | `GET /kpi` |
|---|---|---|
| Rust (SeaORM), Bun (Prisma), Spring Boot JVM and native with jOOQ (auto-commit) | `INSERT … RETURNING` | `SELECT` |
| .NET JIT (EF Core), .NET Native AOT (Npgsql), .NET JIT and Native AOT with Dapper | `DISCARD ALL` and `INSERT`, in one round trip | `DISCARD ALL` and `SELECT`, in one round trip |
| Go (GORM) | `BEGIN`, `INSERT`, `COMMIT` | `SELECT` |
| Quarkus (Panache), Spring Boot JVM and native (Spring Data JPA) | `BEGIN`, `INSERT`, `COMMIT`; pgjdbc sends `BEGIN` with the `INSERT`, so 2 round trips | `SELECT` |
| Python (SQLAlchemy) | `BEGIN`, `INSERT`, `COMMIT` | `BEGIN`, `SELECT`, `ROLLBACK` |

Every write commits once, so every service flushes PostgreSQL's WAL once per event; the differences are round trips and server work. Spring's HikariCP also sends an empty validity check when a connection has been idle for more than 500 ms, which doesn't happen under load. Every service publishes the KPI event the same way, as the rules above say.

## Runtimes and memory

The services keep their runtime's defaults, so the memory and warmup numbers depend on them:

- Java on the JVM runs on the GraalVM CE JDK (`.mise.toml`: `graalvm-jdk-21.0.2` and `graalvm-jdk-25.0.2`), so its top-tier JIT compiler is Graal, not HotSpot's C2. The JVM caps its heap at a quarter of the machine's RAM.
- GraalVM CE native executables (Quarkus, Spring Boot native) use the Serial GC; G1 is only in Oracle GraalVM.
- .NET uses Server GC, the ASP.NET Core default. From .NET 9 it adapts the heap to the load (DATAS), which explains part of the memory gap between .NET 8 and .NET 9 and later.
- Go keeps its GC defaults (`GOGC=100`, no memory limit).
- .NET JIT against Native AOT also changes the data layer: EF Core in `dotnet<v>`, raw SQL through Npgsql in `dotnet<v>aot`, which also sets `InvariantGlobalization`. Their gap isn't only the runtime's. `dotnet<v>dapper` against `dotnet<v>aotdapper` keeps Dapper on both sides, so that pair's gap is the runtime's (and `InvariantGlobalization`).
- The JVM, Go and .NET size their heaps from the machine's RAM, so the memory numbers are only comparable between runs on machines with the same RAM.
