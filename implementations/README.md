# Implementations

Every service implements the [reference service specification](../README.md#reference-service-specification). Each folder's README covers what is specific to that service; the `*.events` folders are shared event libraries.

## Rules for every service

The services must stay comparable. A change to one service's behaviour or configuration applies to all of them, or is recorded as a deviation in that service's README.

- Use the framework's defaults and idiomatic patterns: no tuning, no batching (one message, one `INSERT`), no caching.
- No explicit transactions: one `INSERT` is atomic on its own, and transaction handling differs between frameworks. The exceptions are Python, where SQLAlchemy needs `commit()` / `rollback()`, and Quarkus, where Panache's `persist` needs `@Transactional`.
- RabbitMQ prefetch 50, so the broker is not the bottleneck. Each service still processes one message at a time: prefetch only keeps the next ones ready. The exception is Bun (1): amqplib runs every prefetched message's callback at once.
- Acknowledge each message manually, after its row is stored.
- Publish the `instrumentstatus.kpi.updated` event as a transient message (not persistent) with content type `application/json`, and don't wait for a publisher confirm.
- `POST /instrument-status` validates the event, stores it with the same single `INSERT`, and publishes nothing; it answers `201` with `{"id": n}`, or `400` for malformed JSON or an empty or missing `deviceId`, `previousStatus` or `currentStatus`.
- Read every connection setting from environment variables, with defaults that match `scripts/infrastructure/docker-compose.yml` (user and password `admin`, host `localhost`), and list them in the service's `.env.example`. Use the names the framework expects (`Postgres__Host` in .NET, `DB_HOST` in Go, `DATABASE_URL` in Rust); `run-all-tests.sh` sets each of them.
- The Native AOT services (`dotnet<v>aot`) use raw SQL through `NpgsqlDataSource` and source-generated JSON, because EF Core's Native AOT support is limited.
- Log at INFO: one line per stored event, whether it came from RabbitMQ or `POST /instrument-status` (`Saved instrument status to database with ID: …`), nothing else per HTTP request, and no SQL statements. Where a framework logs more by default, that log is switched off (SeaORM's statement log in Rust, uvicorn's access log in Python).
- Builds have no warnings.

These rules are for a fair comparison, not for production: a real service that writes to a database and publishes a message would need an outbox or a transaction around both.
