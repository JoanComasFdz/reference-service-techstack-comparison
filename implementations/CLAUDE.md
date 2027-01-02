@README.md

## Build and run one service

- Each service's build and start commands, and the environment variables that point it at PostgreSQL, RabbitMQ and its port, are in the `service` section of its `performance-profile.yaml`.
- .NET 7 has no AOT implementation (ASP.NET Core AOT needs .NET 8+).
- Plain `go build` names the binary `go-service`; build with `go build -o goReferenceService` (or `make build`).
- Python has no build step; start it with `./pythonReferenceService` (a wrapper that names the process), not `python3 main.py`.
- Inside the devcontainer, PostgreSQL and RabbitMQ are reached at `performancetest-postgres` / `performancetest-rabbitmq`, not localhost: set the service's host variables when starting it by hand.
- Most services create their table on startup only if it is missing (`EnsureCreated`, `CREATE TABLE IF NOT EXISTS`, `create_all`); Spring Boot (`ddl-auto: update`) and Go (`AutoMigrate`) add columns but don't change or drop them. After changing a table's schema, drop the service's database and recreate it:
  `docker exec performancetest-postgres psql -U admin -d postgres -c "DROP DATABASE IF EXISTS go_db;"`, and the tester creates it again on the next run.
