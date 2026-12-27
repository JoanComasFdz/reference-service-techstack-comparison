# Go reference service

Go 1.27 with `net/http` and gorilla/mux 1.8.1 for HTTP, GORM 1.31.2 (`gorm.io/driver/postgres` 1.6.0, which uses pgx) for PostgreSQL and amqp091-go 1.17.0 for RabbitMQ (versions in `go.mod`). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

On startup GORM's `AutoMigrate` creates the table `go_instrument_status`. It adds missing columns but doesn't change or drop existing ones.

GORM wraps each write in a transaction by default (`SkipDefaultTransaction` is false), so an insert sends `BEGIN`, `INSERT`, `COMMIT`. That default stays, as the [common rules](../README.md#rules-for-every-service) ask.

## Deviations

None.

## Configuration

Environment variables, with the defaults in `config.go` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `DB_HOST` | `localhost` |
| `DB_PORT` | `5432` |
| `DB_USER` | `admin` |
| `DB_PASSWORD` | `admin` |
| `DB_NAME` | `go_db` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USER` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH_COUNT` | `50` |
| `SERVER_PORT` | `8094` |

## Build and run

Go is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). From this folder:

```bash
go build -o goReferenceService
./goReferenceService
```

Pass `-o goReferenceService`: plain `go build` names the binary after the module (`go-service`). `make build` does the same as the command above.

Port 8094, database `go_db`, queue `go`.
