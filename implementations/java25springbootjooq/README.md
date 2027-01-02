# Java 25 Spring Boot jOOQ reference service

The [`java25springboot`](../java25springboot) service with jOOQ instead of Spring Data JPA (Hibernate): Spring Boot 4.2.1 on the JVM (Java 25), Spring Web MVC, `spring-boot-starter-jooq` (jOOQ 3.21.10, the version Spring Boot manages) over the PostgreSQL JDBC driver, and Spring AMQP (versions in `pom.xml`). The event types come from [`java25.events`](../java25.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `java25springboot`, and only there, so the two compare Spring Data JPA with jOOQ:

- `InstrumentStatusRepository.java` writes with jOOQ's `insertInto(…).returningResult(ID)` and reads with `select(…).orderBy(TIMESTAMP.desc()).limit(1)`, on the `DSLContext` Spring Boot configures. `InstrumentStatus` is a record, not a JPA entity.
- The table classes are generated at build time by `jooq-codegen-maven` from `src/main/resources/schema.sql` (jOOQ's `DDLDatabase`, no database needed), into `target/generated-sources/jooq`. A forced type maps `timestamp with time zone` to `Instant`, as the JPA entity does.
- On startup Spring Boot runs the same `schema.sql` (`spring.sql.init.mode: always`): `CREATE TABLE IF NOT EXISTS java25springbootjooq_instrument_status`, the table Hibernate's `ddl-auto: update` creates for `java25springboot`.
- Its own port, database, table and queue, so it can run next to `java25springboot`.

Without a transaction, jOOQ runs each statement in the connection's auto-commit, so an insert sends one `INSERT … RETURNING`; that default stays (Spring Data's `save()` opens a transaction, so `java25springboot` sends `BEGIN`, `INSERT`, `COMMIT`). Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask. On the JVM it runs on the GraalVM CE JDK, whose top-tier JIT compiler is Graal, not HotSpot's C2 ([runtimes and memory](../README.md#runtimes-and-memory)).

Its GraalVM native variant is [`java25springbootgraaljooq`](../java25springbootgraaljooq).

## Deviations

None.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java25springbootjooq_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8113` |

## Build and run

The GraalVM JDK 25 and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first. From this folder:

```bash
(cd ../java25.events && mise exec java@25 -- mvn -q clean install)
mise exec java@25 -- mvn -q clean package -DskipTests
mise exec java@25 -- java -jar target/java25SpringBootJooqReferenceService.jar
```

Port 8113, database `java25springbootjooq_db`, queue `javaSB25Jooq`.
