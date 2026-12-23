# Java 21 Spring Boot reference service

Spring Boot 3.5.16 on the JVM (Java 21): Spring Web, Spring Data JPA (Hibernate) with the PostgreSQL JDBC driver, and Spring AMQP (versions in `pom.xml`). The event types come from [`java21.events`](../java21.events). It implements the [reference service specification](../../README.md#reference-service-specification) and follows the [common rules](../README.md#rules-for-every-service) with one deviation. The listener acknowledges each message manually after the row is stored.

**Spring Boot 3.5, not 4.** The Java 25 Spring services run Spring Boot 4.2.1. Spring Boot 4 builds native executables only with GraalVM 25 or later, so a Java 21 native executable can't be built with it: GraalVM 25 would compile it against Java 25's class library. Both Java 21 Spring services stay on 3.5.16, the last open-source 3.5 release (its open-source support ended on 30 June 2026), so that the Java 21 JVM and native services still differ only in JIT against AOT. Compare them with the Java 25 Spring services knowing that the framework version differs too.

On startup Hibernate (`ddl-auto: update`) creates the table `java21springboot_instrument_status`. It adds missing columns but doesn't change or drop existing ones.

Spring Data's `save()` runs in a transaction, so an insert sends `BEGIN`, `INSERT`, `COMMIT`; that default stays. Spring AMQP publishes persistent messages by default, so the KPI publish sets them non-persistent, as the [common rules](../README.md#rules-for-every-service) ask. On the JVM it runs on the GraalVM CE JDK, whose top-tier JIT compiler is Graal, not HotSpot's C2 ([runtimes and memory](../README.md#runtimes-and-memory)).

## Configuration

Environment variables, with the defaults in `src/main/resources/application.yml` (`.env.example` lists them):

| Variable | Default |
|---|---|
| `POSTGRES_HOST` | `localhost` |
| `POSTGRES_PORT` | `5432` |
| `POSTGRES_DB` | `java21springboot_db` |
| `POSTGRES_USERNAME` | `admin` |
| `POSTGRES_PASSWORD` | `admin` |
| `RABBITMQ_HOST` | `localhost` |
| `RABBITMQ_PORT` | `5672` |
| `RABBITMQ_USERNAME` | `admin` |
| `RABBITMQ_PASSWORD` | `admin` |
| `RABBITMQ_PREFETCH` | `50` |
| `SERVER_PORT` | `8097` |

## Build and run

The GraalVM JDK 21 and Maven are pinned in [`.mise.toml`](../../.mise.toml) and installed by [`setup-environment.sh`](../../scripts/infrastructure/setup/setup-environment.sh). Run Maven with the matching JDK, and install the events library first. From this folder:

```bash
(cd ../java21.events && mise exec java@21 -- mvn -q clean install)
mise exec java@21 -- mvn -q clean package -DskipTests
mise exec java@21 -- java -jar target/java21SpringBootReferenceService.jar
```

Port 8097, database `java21springboot_db`, queue `javaSB`.
