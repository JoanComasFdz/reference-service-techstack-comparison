# Bun reference service

TypeScript on Bun, with `Bun.serve` for HTTP, Prisma 6 (`@prisma/client` ^6.19.3) for PostgreSQL and amqplib ^0.10.9 for RabbitMQ (versions in `package.json`). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service), with two deviations.

## Deviations

**Prefetch 1, not 50.** amqplib's `channel.consume()` calls the callback for every prefetched message at once, so with prefetch 50 up to 50 messages would be processed in parallel. Prefetch 1 keeps processing sequential, as in the other services, at the cost of one broker round trip per message. This puts Bun at a disadvantage in the event-processing numbers. See amqplib issues [#495](https://github.com/amqp-node/amqplib/issues/495) and [#662](https://github.com/amqp-node/amqplib/issues/662).

**Schema created with raw SQL.** Running `prisma db push` from inside the service hangs (the child process never finishes), so on startup the service creates `bun_instrument_status` and its `timestamp` index with `CREATE TABLE IF NOT EXISTS` through `$executeRawUnsafe`. `prisma/schema.prisma` still defines the model for the generated client. When you change the table, change both.

## Configuration

Environment variables, with the defaults in `index.ts` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_USER` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `POSTGRES_DB` | `bun_db` |
| `DATABASE_URL` | built from the `POSTGRES_*` variables; wins over them when set |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USER` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH_COUNT` | `1` |
| `EXCHANGE_NAME` | `referenceservice.comparison` |
| `QUEUE_NAME` | `bun` |
| `ROUTING_KEY_STATUS_CHANGED` | `instrument.status.changed` |
| `ROUTING_KEY_KPI_UPDATED` | `instrumentstatus.kpi.updated` |
| `HTTP_PORT` | `8090` |

## Build and run

Bun is pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). From this folder:

```bash
bun install && bunx prisma generate && bun run build
./bunReferenceService
```

`bun run build` compiles a standalone executable, `bunReferenceService`. During development, `bun start` (or `bun dev`, with reload on change) runs `index.ts` directly.

Port 8090, database `bun_db`, queue `bun`.
