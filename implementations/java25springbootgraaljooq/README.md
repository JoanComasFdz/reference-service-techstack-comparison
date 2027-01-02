# Java 25 Spring Boot GraalVM jOOQ reference service

The [`java25springbootgraal`](../java25springbootgraal) service with jOOQ instead of Spring Data JPA (Hibernate), built for GraalVM Native Image: Spring Boot 4.2.1 (Java 25) with Spring Web MVC, `spring-boot-starter-jooq` (jOOQ 3.21.10) over the PostgreSQL JDBC driver, and Spring AMQP, plus GraalVM's `native-maven-plugin` (versions in `pom.xml`). The event types come from [`java25.events`](../java25.events). It runs as a native executable for benchmarks, or as a JAR on the JVM for quick runs. It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service).

It is [`java25springbootjooq`](../java25springbootjooq) built the way `java25springbootgraal` builds `java25springboot`:

- `StatusChangedHandler.java` registers the event classes with `@RegisterReflectionForBinding`, so Jackson can (de)serialize them in the native executable. Spring's AOT processing generates the rest.
- `NativeHintsConfig.java` adds the array class of each jOOQ built-in data type's Java type to the image. jOOQ registers those array types when it loads its data types, and without them it fails on startup with a `NullPointerException` in `DefaultDataType` (the reachability metadata GraalVM applies for jOOQ, written for 3.20, doesn't include them). The repository maps rows with `Records.mapping`, not reflection, so it needs no hints.
- `pom.xml` has a `native` profile that compiles the native executable during `package`.
- It has its own port, database, table (`java25springbootgraaljooq_instrument_status`) and queue, so it can run next to the other Spring Boot services.

As in `java25springbootjooq`, the table classes are generated from `src/main/resources/schema.sql`, which Spring Boot also runs on startup, and an insert sends one `INSERT … RETURNING` in auto-commit. Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask.

## Deviations

None.

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java25springbootgraaljooq_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8114` |

## Build and run

The GraalVM JDK 25 (which includes `native-image`) and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first:

```bash
(cd ../java25.events && mise exec java@25 -- mvn -q clean install)
```

Native executable (what `run-all-tests.sh --native` uses; the build takes several minutes):

```bash
mise exec java@25 -- mvn -q clean package -Pnative -DskipTests
./target/java25SpringBootGraalJooqReferenceService
```

JAR on the JVM (what `run-all-tests.sh` uses without `--native`):

```bash
mise exec java@25 -- mvn -q clean package -DskipTests
mise exec java@25 -- java -jar target/java25SpringBootGraalJooqReferenceService.jar
```

Port 8114, database `java25springbootgraaljooq_db`, queue `javaSB25GraalJooq`.
