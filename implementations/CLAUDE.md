@README.md

## Build and run one service

- Build commands are the ones `scripts/tools/testing/run-all-tests.sh` uses (`test_service` calls); start commands are next to them.
- .NET 7 has no AOT implementation (ASP.NET Core AOT needs .NET 8+).
- Plain `go build` names the binary `go-service`; build with `go build -o goReferenceService` (or `make build`).
- Python has no build step; start it with `./pythonReferenceService` (a wrapper that names the process), not `python3 main.py`.
- Inside the devcontainer, PostgreSQL and RabbitMQ are reached at `performancetest-postgres` / `performancetest-rabbitmq`, not localhost: set the service's host variables when starting it by hand.
- Most services create their table on startup only if it is missing (`EnsureCreated`, `CREATE TABLE IF NOT EXISTS`, `create_all`); Spring Boot (`ddl-auto: update`) and Go (`AutoMigrate`) add columns but don't change or drop them. After changing a table's schema, drop the service's database and recreate it:
  `docker exec performancetest-postgres psql -U admin -d postgres -c "DROP DATABASE IF EXISTS go_db;"`, then run `scripts/infrastructure/create-databases.sql` again.
