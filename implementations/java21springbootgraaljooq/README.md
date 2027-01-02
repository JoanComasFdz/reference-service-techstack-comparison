# Java 21 Spring Boot GraalVM jOOQ reference service

The [`java21springbootgraal`](../java21springbootgraal) service with jOOQ instead of Spring Data JPA (Hibernate), built for GraalVM Native Image: Spring Boot 3.5.16 (Java 21) with Spring Web, `spring-boot-starter-jooq` (jOOQ 3.19.35) over the PostgreSQL JDBC driver, and Spring AMQP, plus GraalVM's `native-maven-plugin` (versions in `pom.xml`). The event types come from [`java21.events`](../java21.events). It runs as a native executable for benchmarks, or as a JAR on the JVM for quick runs. It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

It is [`java21springbootjooq`](../java21springbootjooq) built the way `java21springbootgraal` builds `java21springboot`:

- `StatusChangedHandler.java` registers the event classes with `@RegisterReflectionForBinding`, so Jackson can (de)serialize them in the native executable. Spring's AOT processing generates the rest.
- `NativeHintsConfig.java` adds the array class of each jOOQ built-in data type's Java type to the image. It is the same class as in [`java25springbootgraaljooq`](../java25springbootgraaljooq), where jOOQ 3.21 fails on startup without it, minus the ClickHouse data types that jOOQ 3.19 doesn't have. Whether jOOQ 3.19 needs it wasn't checked: it keeps the two native jOOQ services the same. The repository maps rows with `Records.mapping`, not reflection, so it needs no hints.
- `pom.xml` has a `native` profile that compiles the native executable during `package`.
- It has its own port, database, table (`java21springbootgraaljooq_instrument_status`) and queue, so it can run next to the other Spring Boot services.

As in `java21springbootjooq`, the table classes are generated from `src/main/resources/schema.sql`, which Spring Boot also runs on startup, and an insert sends one `INSERT … RETURNING` in auto-commit. Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask.

## Deviations

**Spring Boot 3.5, not 4.** The Java 25 Spring services run Spring Boot 4.2.1. Spring Boot 4 builds native executables only with GraalVM 25 or later, so a Java 21 native executable can't be built with it: GraalVM 25 would compile it against Java 25's class library. Both Java 21 Spring services stay on 3.5.16, the last open-source 3.5 release (its open-source support ended on 30 June 2026), so that the Java 21 JVM and native services still differ only in JIT against AOT. Compare them with the Java 25 Spring services knowing that the framework version differs too.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java21springbootgraaljooq_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8123` |

## Build and run

The GraalVM JDK 21 (which includes `native-image`) and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first:

```bash
(cd ../java21.events && mise exec java@21 -- mvn -q clean install)
```

Native executable (what `run-all-tests.sh --native` uses; the build takes several minutes):

```bash
mise exec java@21 -- mvn -q clean package -Pnative -DskipTests
./target/java21SpringBootGraalJooqReferenceService
```

JAR on the JVM (what `run-all-tests.sh` uses without `--native`):

```bash
mise exec java@21 -- mvn -q clean package -DskipTests
mise exec java@21 -- java -jar target/java21SpringBootGraalJooqReferenceService.jar
```

Port 8123, database `java21springbootgraaljooq_db`, queue `javaSBGraalJooq`.
