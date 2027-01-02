# Java 21 Spring Boot jOOQ reference service

The [`java21springboot`](../java21springboot) service with jOOQ instead of Spring Data JPA (Hibernate): Spring Boot 3.5.16 on the JVM (Java 21), Spring Web, `spring-boot-starter-jooq` (jOOQ 3.19.35, the version Spring Boot manages) over the PostgreSQL JDBC driver, and Spring AMQP (versions in `pom.xml`). The event types come from [`java21.events`](../java21.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

How it differs from `java21springboot`, and only there, so the two compare Spring Data JPA with jOOQ:

- `InstrumentStatusRepository.java` writes with jOOQ's `insertInto(…).returningResult(ID)` and reads with `select(…).orderBy(TIMESTAMP.desc()).limit(1)`, on the `DSLContext` Spring Boot configures. `InstrumentStatus` is a record, not a JPA entity.
- The table classes are generated at build time by `jooq-codegen-maven` from `src/main/resources/schema.sql` (jOOQ's `DDLDatabase`, no database needed), into `target/generated-sources/jooq`. A forced type maps `timestamp with time zone` to `Instant`, as the JPA entity does.
- On startup Spring Boot runs the same `schema.sql` (`spring.sql.init.mode: always`): `CREATE TABLE IF NOT EXISTS java21springbootjooq_instrument_status`, the table Hibernate's `ddl-auto: update` creates for `java21springboot`.
- Its own port, database, table and queue, so it can run next to `java21springboot`.

Without a transaction, jOOQ runs each statement in the connection's auto-commit, so an insert sends one `INSERT … RETURNING`; that default stays (Spring Data's `save()` opens a transaction, so `java21springboot` sends `BEGIN`, `INSERT`, `COMMIT`). Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask. On the JVM it runs on the GraalVM CE JDK, whose top-tier JIT compiler is Graal, not HotSpot's C2 ([runtimes and memory](../README.md#runtimes-and-memory)).

Its GraalVM native variant is [`java21springbootgraaljooq`](../java21springbootgraaljooq).

## Deviations

**Spring Boot 3.5, not 4.** The Java 25 Spring services run Spring Boot 4.2.1. Spring Boot 4 builds native executables only with GraalVM 25 or later, so a Java 21 native executable can't be built with it: GraalVM 25 would compile it against Java 25's class library. Both Java 21 Spring services stay on 3.5.16, the last open-source 3.5 release (its open-source support ended on 30 June 2026), so that the Java 21 JVM and native services still differ only in JIT against AOT. Compare them with the Java 25 Spring services knowing that the framework version differs too.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java21springbootjooq_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8122` |

## Build and run

The GraalVM JDK 21 and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first. From this folder:

```bash
(cd ../java21.events && mise exec java@21 -- mvn -q clean install)
mise exec java@21 -- mvn -q clean package -DskipTests
mise exec java@21 -- java -jar target/java21SpringBootJooqReferenceService.jar
```

Port 8122, database `java21springbootjooq_db`, queue `javaSBJooq`.
