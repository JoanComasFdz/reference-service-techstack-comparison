# Implementations

Every service implements the same spec (`README.md`, "Reference Service Specification"): consume `instrument.status.changed`, insert one row, publish `instrumentstatus.kpi.updated`, serve `GET /kpi`.

## Rules for every service (fair comparison)

- Use the framework's defaults and idiomatic patterns; no tuning, batching (one message = one INSERT) or caching.
- No explicit transactions: framework auto-commit, except Python (SQLAlchemy needs `commit()` / `rollback()`).
- RabbitMQ prefetch 50, except Bun (1: amqplib runs every prefetched message's callback at once). Acknowledge manually, after the row is stored.
- Read every connection setting from environment variables, with defaults matching `scripts/infrastructure/docker-compose.yml` (admin/admin, localhost); document them in the service's `.env.example`. Use the variable names the service's framework expects (they differ: `Postgres__Host` in .NET, `DB_HOST` in Go, `DATABASE_URL` in Rust); `run-all-tests.sh` exports each of them.
- The Native AOT services (`dotnet<v>aot`) use raw SQL through `NpgsqlDataSource` and source-generated JSON, not EF Core; keep them that way.
- Builds stay warning-free.

## Build and run one service

- Build commands are the ones `scripts/tools/testing/run-all-tests.sh` uses (`test_service` calls); start commands are next to them.
- .NET 7 has no AOT implementation (ASP.NET Core AOT needs .NET 8+).
- Plain `go build` names the binary `go-service`; build with `go build -o goReferenceService` (or `make build`).
- Python has no build step; start it with `./pythonReferenceService` (a wrapper that names the process), not `python3 main.py`.
- Inside the devcontainer, PostgreSQL and RabbitMQ are reached at `performancetest-postgres` / `performancetest-rabbitmq`, not localhost: set the service's host variables when starting it by hand.
- Most services create their table on startup only if it is missing (`EnsureCreated`, `CREATE TABLE IF NOT EXISTS`, `create_all`); Spring Boot (`ddl-auto: update`) and Go (`AutoMigrate`) add columns but don't change or drop them. After changing a table's schema, drop the service's database and recreate it:
  `docker exec performancetest-postgres psql -U admin -d postgres -c "DROP DATABASE IF EXISTS go_db;"`, then run `scripts/infrastructure/create-databases.sql` again.
