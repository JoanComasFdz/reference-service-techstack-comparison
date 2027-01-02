#!/bin/bash

# Master Test Automation Script
# Builds, starts, tests and stops every reference service, one after another, then writes the comparison.
# A service that fails to build or test is recorded and the run goes on; the script exits 1 at the end.
# A service whose API load test was aborted (the tester exits 4: reports saved, API numbers partial) is listed as
# partial; with partial services and no failures, the script exits 4.

set -euo pipefail

# Configuration
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"

# Source shared library
source "${ROOT_DIR}/scripts/common.sh"

COMPOSE_FILE="$ROOT_DIR/scripts/infrastructure/docker-compose.yml"
POSTGRES_CONTAINER="performancetest-postgres"
RABBITMQ_CONTAINER="performancetest-rabbitmq"
DB_USER="${POSTGRES_USER:-admin}"
RABBITMQ_USER="${RABBITMQ_USER:-admin}"
RABBITMQ_VHOST="/"

# Default test configuration
NUM_EVENTS=10000
API_DURATION="30s"
API_WORKERS=1
GRAAL_MODE="jar"  # Default to jar for quick testing; use --native for native executables
MAX_SERVICE_STARTUP_WAIT=90  # Maximum time (in seconds) to wait for a service to answer HTTP
RESULTS_FOLDER=""  # Set after argument parsing
FAILED_SERVICES=()  # Services that failed to build or test; the run goes on and exits non-zero at the end
PARTIAL_SERVICES=()  # Services whose API load test was aborted (tester exit 4): reports saved, API numbers partial
TESTER_EXIT_PARTIAL=4  # The tester's exit code for a run that finished with an aborted API test

DOTNET_TESTER_DIR="$ROOT_DIR/performance-tester-dotnet/src/PerformanceTester.Cli"
DOTNET_TESTER_BIN="$DOTNET_TESTER_DIR/bin/Release/net11.0/performance-tester"

# .NET: a JIT and (where the version supports it) a Native AOT implementation per version,
# implementations/dotnet<v> and dotnet<v>aot, whose queues are named dotnet<v> and dotnet<v>aot.
# A version without an AOT port has no AOT implementation (.NET 7: ASP.NET Core AOT needs .NET 8+).
DOTNET_VERSIONS=(7 8 9 10 11)
declare -A DOTNET_JIT_PORTS=([7]=8110 [8]=8108 [9]=8092 [10]=8104 [11]=8106)
declare -A DOTNET_AOT_PORTS=([8]=8109 [9]=8093 [10]=8105 [11]=8107)
# Dapper instead of EF Core (JIT) or raw Npgsql (AOT), one twin per implementation above:
# implementations/dotnet<v>dapper and dotnet<v>aotdapper, whose queues are named after their folders.
declare -A DOTNET_DAPPER_JIT_PORTS=([7]=8115 [8]=8116 [9]=8118 [10]=8111 [11]=8120)
declare -A DOTNET_DAPPER_AOT_PORTS=([8]=8117 [9]=8119 [10]=8112 [11]=8121)

# Show usage
show_usage() {
    cat << EOF
Usage: $0 [OPTIONS]

Master test automation script for performance test services.

OPTIONS:
    -e, --events NUM        Number of events to publish/consume (default: 10000)
    -d, --duration TIME     API test duration (e.g., 5s, 1m, 2h) (default: 30s)
    -w, --workers NUM       Number of concurrent API workers (default: 1, the baseline;
                            runs with more aren't ranked against 1-worker runs)
    -n, --native            Build GraalVM services as native executables (default: jar mode)
                            Note: Native builds take ~10 minutes but provide better benchmarks
    -r, --results-folder    Folder to save test results (default: ./performance-tester-dotnet/test-results)
    -h, --help              Show this help message

EXAMPLES:
    # Run with defaults (10000 events, 30s API test, 1 worker, JAR mode for GraalVM)
    $0

    # Quick test with 100 events and 5 second API test
    $0 --events 100 --duration 5s

    # Beyond the baseline: 50000 events, 2 minute API test, 4 workers (not comparable with 1-worker runs)
    $0 -e 50000 -d 2m -w 4

    # Full native build for accurate GraalVM benchmarks (takes longer)
    $0 --native

SERVICES TESTED (in this order):
    Bun (8090)
    .NET JIT and Native AOT, one pair per version:
       .NET 7 (8110, JIT only), .NET 8 (8108 / 8109), .NET 9 (8092 / 8093), .NET 10 (8104 / 8105), .NET 11 (8106 / 8107)
       .NET with Dapper, one twin each: .NET 7 (8115), .NET 8 (8116 / 8117), .NET 9 (8118 / 8119), .NET 10 (8111 / 8112), .NET 11 (8120 / 8121)
    Go (8094)
    Java 21: Quarkus GraalVM (8096), Spring Boot (8097), Spring Boot GraalVM (8098),
       Spring Boot with jOOQ (8122), Spring Boot GraalVM with jOOQ (8123)
    Java 25: Quarkus GraalVM (8103), Spring Boot (8101), Spring Boot GraalVM (8102),
       Spring Boot with jOOQ (8113), Spring Boot GraalVM with jOOQ (8114)
    Python (8099)
    Rust (8100)

EOF
}

# Parse command-line arguments
parse_args() {
    while [[ $# -gt 0 ]]; do
        case $1 in
            -e|--events)
                NUM_EVENTS="$2"
                if ! [[ "$NUM_EVENTS" =~ ^[0-9]+$ ]]; then
                    log_error "Events must be a positive number"
                    exit 1
                fi
                shift 2
                ;;
            -d|--duration)
                API_DURATION="$2"
                if ! [[ "$API_DURATION" =~ ^[0-9]+[smh]$ ]]; then
                    log_error "Duration must be in format: NUMBER[s|m|h] (e.g., 30s, 5m, 2h)"
                    exit 1
                fi
                shift 2
                ;;
            -w|--workers)
                API_WORKERS="$2"
                if ! [[ "$API_WORKERS" =~ ^[0-9]+$ ]]; then
                    log_error "Workers must be a positive number"
                    exit 1
                fi
                shift 2
                ;;
            -n|--native)
                GRAAL_MODE="native"
                shift
                ;;
            -r|--results-folder)
                RESULTS_FOLDER="$2"
                if [[ -z "$RESULTS_FOLDER" ]]; then
                    log_error "Results folder cannot be empty"
                    exit 1
                fi
                shift 2
                ;;
            -h|--help)
                show_usage
                exit 0
                ;;
            *)
                log_error "Unknown option: $1"
                show_usage
                exit 1
                ;;
        esac
    done
}

################################################################################
# Infrastructure
################################################################################

# Start PostgreSQL and RabbitMQ (a no-op for what already runs) and wait until both accept connections
start_infrastructure() {
    log_section "Starting Docker Infrastructure"
    check_docker || exit 1
    docker_compose -f "$COMPOSE_FILE" up -d
    # -h 127.0.0.1: on first start the image runs a temporary server on the Unix socket only, to initialise the cluster
    wait_for_ready 120 "$POSTGRES_CONTAINER" pg_isready -h 127.0.0.1 -U "$DB_USER" -d postgres || exit 1
    wait_for_ready 120 "$RABBITMQ_CONTAINER" rabbitmq-diagnostics -q ping || exit 1
    log_success "Docker infrastructure is ready"
}

# Create the databases that don't exist yet (create-databases.sql is idempotent)
ensure_databases() {
    log_section "Ensuring All Databases Exist"
    docker exec -i "$POSTGRES_CONTAINER" psql -U "$DB_USER" -d postgres \
        < "$ROOT_DIR/scripts/infrastructure/create-databases.sql" > /dev/null
    log_success "All databases are ready"
}

# Delete and recreate the vhost: removes every queue and exchange an earlier (aborted) run left behind
clear_rabbitmq() {
    log_section "Clearing RabbitMQ Queues"
    docker exec "$RABBITMQ_CONTAINER" rabbitmqctl delete_vhost "$RABBITMQ_VHOST" 2>/dev/null || true
    docker exec "$RABBITMQ_CONTAINER" rabbitmqctl add_vhost "$RABBITMQ_VHOST"
    docker exec "$RABBITMQ_CONTAINER" rabbitmqctl set_permissions -p "$RABBITMQ_VHOST" "$RABBITMQ_USER" ".*" ".*" ".*"
    log_success "RabbitMQ vhost reset complete"
}

################################################################################
# Service lifecycle
################################################################################

# Function to kill a process by PID
kill_process() {
    local pid=$1
    if [ -n "$pid" ] && ps -p "$pid" > /dev/null 2>&1; then
        log_info "Killing process $pid"
        kill "$pid" 2>/dev/null || true
        sleep 2
        # Force kill if still running
        if ps -p "$pid" > /dev/null 2>&1; then
            log_warn "Force killing process $pid"
            kill -9 "$pid" 2>/dev/null || true
        fi
    fi
}

# Kill whatever listens on a port (a launcher's children included, e.g. `mise exec ... java`)
kill_by_port() {
    local port=$1
    local pids
    pids=$(lsof -ti ":$port" 2>/dev/null || true)
    if [ -z "$pids" ]; then
        pids=$(ss -tlnp 2>/dev/null | grep ":$port " | sed -n 's/.*pid=\([0-9]*\).*/\1/p' | sort -u || true)
    fi
    local pid
    for pid in $pids; do
        kill_process "$pid"
    done
}

# Wait until the service answers HTTP. Any response counts, 404 included: /kpi returns 404 while the database is
# empty. Without --fail, curl exits 0 for any HTTP response and non-zero when nothing answers.
wait_for_service() {
    local port=$1
    local deadline=$((SECONDS + MAX_SERVICE_STARTUP_WAIT))
    log_info "Waiting for the service on port $port to answer HTTP (max ${MAX_SERVICE_STARTUP_WAIT}s)"
    until curl -s -o /dev/null --max-time 2 "http://localhost:$port/kpi"; do
        if (( SECONDS >= deadline )); then
            log_error "Nothing answered on port $port within ${MAX_SERVICE_STARTUP_WAIT}s"
            return 1
        fi
        sleep 1
    done
    log_success "Service is responding on port $port"
}

# Start a built service, test it, stop it.
# Usage: run_test <service_name> <port> <start_command> <app_dir> <queue_name>
# On success the service's queue is deleted; on failure (recorded in FAILED_SERVICES) it is kept for debugging but
# unbound. Either way it stops collecting the next services' events, which RabbitMQ would otherwise route and store
# on the same machine during their measured windows (the tester only purges queues, it doesn't delete them).
run_test() {
    local service_name=$1
    local port=$2
    local start_command=$3
    local app_dir=$4
    local queue_name=$5
    local log_file="/tmp/performancetest-${service_name}.log"

    log_section "Testing: $service_name (Port: $port)"

    # Kill any existing process on the port
    kill_by_port "$port"

    log_info "Starting $service_name: $start_command (in $app_dir)"
    cd "$app_dir"

    # Each service has its own database (lowercase to match create-databases.sql)
    local db_name="${service_name%ReferenceService}_db"
    db_name="${db_name,,}"

    # Only the infrastructure hosts are passed on: they differ inside a container (detect_container_environment).
    # Everything else (ports, credentials, database names) uses each service's defaults, which match
    # docker-compose.yml, or whatever the caller exported.
    export POSTGRES_HOST RABBITMQ_HOST
    export DB_HOST="$POSTGRES_HOST"           # Go
    export Postgres__Host="$POSTGRES_HOST"    # .NET
    export RabbitMQ__Host="$RABBITMQ_HOST"    # .NET
    # Rust reads only URLs; Bun prefers DATABASE_URL over its POSTGRES_* variables
    export DATABASE_URL="postgresql://${POSTGRES_USER:-admin}:${POSTGRES_PASSWORD:-admin}@${POSTGRES_HOST}:${POSTGRES_PORT:-5432}/${db_name}"
    export RABBITMQ_URL="amqp://${RABBITMQ_USER:-admin}:${RABBITMQ_PASSWORD:-admin}@${RABBITMQ_HOST}:${RABBITMQ_PORT:-5672}"

    eval "$start_command" > "$log_file" 2>&1 &
    local app_pid=$!
    log_info "Service started with PID: $app_pid"

    local failure=""
    local partial=false
    if ! wait_for_service "$port"; then
        failure="did not start (log: $log_file)"
        cat "$log_file" || true
    else
        local tester_exit=0
        "$DOTNET_TESTER_BIN" test \
            --port "$port" \
            --events "$NUM_EVENTS" \
            --api-duration "$API_DURATION" \
            --api-workers "$API_WORKERS" \
            --results-folder "$RESULTS_FOLDER" \
            --database "$db_name" || tester_exit=$?
        if [ "$tester_exit" -eq "$TESTER_EXIT_PARTIAL" ]; then
            partial=true
        elif [ "$tester_exit" -ne 0 ]; then
            failure="test failed with exit code $tester_exit (log: $log_file)"
        fi
    fi

    log_info "Stopping $service_name..."
    kill_process "$app_pid"
    kill_by_port "$port"  # in case the process spawned children

    if [ -n "$failure" ]; then
        log_error "$service_name: $failure"
        FAILED_SERVICES+=("$service_name")
        unbind_queue "$queue_name" || true
        return 0
    fi

    delete_queue "$queue_name" || true
    if [ "$partial" = true ]; then
        log_warn "$service_name: API test aborted, its API numbers are partial (log: $log_file)"
        PARTIAL_SERVICES+=("$service_name")
        echo ""
        return 0
    fi
    log_success "Completed testing $service_name"
    echo ""
}

# Build a service, then run_test it; a failed build is recorded and the service skipped.
# Usage: test_service <service_name> <port> <implementation_dir> <queue_name> <build_command> <start_command>
test_service() {
    local service_name=$1
    local port=$2
    local app_dir="$ROOT_DIR/implementations/$3"
    local queue_name=$4
    local build_command=$5
    local start_command=$6

    log_section "Building $service_name"
    log_info "Command: $build_command"
    if ! (cd "$app_dir" && eval "$build_command"); then
        log_error "Failed to build $service_name"
        FAILED_SERVICES+=("$service_name (build)")
        return 0
    fi

    run_test "$service_name" "$port" "$start_command" "$app_dir" "$queue_name"
}

# Queue names, as each Java implementation declares them
quarkus_queue() { if [ "$1" = 21 ]; then echo "javaQuarkusGraal"; else echo "javaQuarkusGraal$1"; fi; }
springboot_queue() { if [ "$1" = 21 ]; then echo "javaSB"; else echo "javaSB$1"; fi; }
springboot_graal_queue() { if [ "$1" = 21 ]; then echo "javaSBGraal"; else echo "javaSB$1Graal"; fi; }
springboot_jooq_queue() { if [ "$1" = 21 ]; then echo "javaSBJooq"; else echo "javaSB$1Jooq"; fi; }
springboot_graal_jooq_queue() { if [ "$1" = 21 ]; then echo "javaSBGraalJooq"; else echo "javaSB$1GraalJooq"; fi; }

# The three Java services of one Java version, after its shared events library.
# GraalVM services run as native executables with --native, otherwise as JARs on the JVM (quick mode).
# Spring Boot with jOOQ instead of Spring Data JPA runs when its two ports are given.
# Usage: test_java_version <21|25> <mise_java_version> <quarkus_port> <springboot_port> <springboot_graal_port> \
#            [<springboot_jooq_port> <springboot_graal_jooq_port>]
test_java_version() {
    local java=$1
    local version=$2
    local quarkus_port=$3 springboot_port=$4 springboot_graal_port=$5
    local springboot_jooq_port=${6:-} springboot_graal_jooq_port=${7:-}

    if [ -z "$version" ]; then
        log_error "Java $java not found in mise: run ./scripts/infrastructure/setup/setup-environment.sh (or mise install java@$java)"
        FAILED_SERVICES+=("Java $java services (Java $java not installed)")
        return 0
    fi

    local mvn="mise exec java@$version -- mvn -q"
    local jvm="mise exec java@$version -- java -jar"

    log_section "Building Shared Java $java Library (Java $version)"
    if ! (cd "$ROOT_DIR/implementations/java${java}.events" && $mvn clean install); then
        log_error "Failed to build java${java}.events"
        FAILED_SERVICES+=("Java $java services (java${java}.events build)")
        return 0
    fi

    local quarkus="java${java}QuarkusReferenceService"
    local springboot="java${java}SpringBootReferenceService"
    local springboot_graal="java${java}SpringBootGraalReferenceService"

    if [ "$GRAAL_MODE" = "native" ]; then
        test_service "$quarkus" "$quarkus_port" "java${java}quarkusgraal" "$(quarkus_queue "$java")" \
            "$mvn clean package -Pnative -DskipTests" "./target/${quarkus}-runner"
    else
        test_service "$quarkus" "$quarkus_port" "java${java}quarkusgraal" "$(quarkus_queue "$java")" \
            "$mvn clean package -DskipTests" "$jvm target/${quarkus}.jar"
    fi

    test_service "$springboot" "$springboot_port" "java${java}springboot" "$(springboot_queue "$java")" \
        "$mvn clean package -DskipTests" "$jvm target/${springboot}.jar"

    if [ "$GRAAL_MODE" = "native" ]; then
        test_service "$springboot_graal" "$springboot_graal_port" "java${java}springbootgraal" "$(springboot_graal_queue "$java")" \
            "$mvn clean package -Pnative -DskipTests" "./target/${springboot_graal}"
    else
        test_service "$springboot_graal" "$springboot_graal_port" "java${java}springbootgraal" "$(springboot_graal_queue "$java")" \
            "$mvn clean package -DskipTests" "$jvm target/${springboot_graal}.jar"
    fi

    if [ -z "$springboot_jooq_port" ]; then
        return 0
    fi

    local springboot_jooq="java${java}SpringBootJooqReferenceService"
    local springboot_graal_jooq="java${java}SpringBootGraalJooqReferenceService"

    test_service "$springboot_jooq" "$springboot_jooq_port" "java${java}springbootjooq" "$(springboot_jooq_queue "$java")" \
        "$mvn clean package -DskipTests" "$jvm target/${springboot_jooq}.jar"

    if [ "$GRAAL_MODE" = "native" ]; then
        test_service "$springboot_graal_jooq" "$springboot_graal_jooq_port" "java${java}springbootgraaljooq" "$(springboot_graal_jooq_queue "$java")" \
            "$mvn clean package -Pnative -DskipTests" "./target/${springboot_graal_jooq}"
    else
        test_service "$springboot_graal_jooq" "$springboot_graal_jooq_port" "java${java}springbootgraaljooq" "$(springboot_graal_jooq_queue "$java")" \
            "$mvn clean package -DskipTests" "$jvm target/${springboot_graal_jooq}.jar"
    fi
}

################################################################################
# Main
################################################################################

main() {
    parse_args "$@"

    # Set default results folder if not explicitly provided
    if [[ -z "$RESULTS_FOLDER" ]]; then
        RESULTS_FOLDER="$ROOT_DIR/performance-tester-dotnet/test-results"
    fi

    if ! activate_mise; then
        log_error "Failed to activate mise"
        exit 1
    fi
    detect_java_versions
    detect_container_environment

    log_section "Performance Test - Automated Test Suite"
    log_info "Test Configuration:"
    log_info "  Events: $NUM_EVENTS"
    log_info "  API Duration: $API_DURATION"
    log_info "  API Workers: $API_WORKERS"
    log_info "  GraalVM Mode: $GRAAL_MODE"
    log_info "  Results Folder: $RESULTS_FOLDER"
    echo ""

    start_infrastructure
    ensure_databases
    clear_rabbitmq

    log_section "Building Performance Tester (Release)"
    dotnet build "$DOTNET_TESTER_DIR" -c Release -v quiet
    log_success "Performance tester built successfully"

    test_service "bunReferenceService" 8090 "bun" "bun" \
        "bun install && bunx prisma generate && bun run build" "./bunReferenceService"

    local v
    for v in "${DOTNET_VERSIONS[@]}"; do
        test_service "dotnet${v}ReferenceService" "${DOTNET_JIT_PORTS[$v]}" "dotnet$v" "dotnet$v" \
            "dotnet build -c Release -v quiet" "dotnet bin/Release/net$v.0/dotnet${v}ReferenceService.dll"
        if [ -n "${DOTNET_AOT_PORTS[$v]:-}" ]; then
            test_service "dotnet${v}AotReferenceService" "${DOTNET_AOT_PORTS[$v]}" "dotnet${v}aot" "dotnet${v}aot" \
                "dotnet publish *.csproj -c Release -v quiet" "./bin/Release/net$v.0/linux-x64/publish/dotnet${v}AotReferenceService"
        fi
        if [ -n "${DOTNET_DAPPER_JIT_PORTS[$v]:-}" ]; then
            test_service "dotnet${v}DapperReferenceService" "${DOTNET_DAPPER_JIT_PORTS[$v]}" "dotnet${v}dapper" "dotnet${v}dapper" \
                "dotnet build -c Release -v quiet" "dotnet bin/Release/net$v.0/dotnet${v}DapperReferenceService.dll"
        fi
        if [ -n "${DOTNET_DAPPER_AOT_PORTS[$v]:-}" ]; then
            test_service "dotnet${v}AotDapperReferenceService" "${DOTNET_DAPPER_AOT_PORTS[$v]}" "dotnet${v}aotdapper" "dotnet${v}aotdapper" \
                "dotnet publish *.csproj -c Release -v quiet" "./bin/Release/net$v.0/linux-x64/publish/dotnet${v}AotDapperReferenceService"
        fi
    done

    test_service "goReferenceService" 8094 "go" "go" \
        "go build -o goReferenceService" "./goReferenceService"

    test_java_version 21 "$JAVA_21_VERSION" 8096 8097 8098 8122 8123
    test_java_version 25 "$JAVA_25_VERSION" 8103 8101 8102 8113 8114

    # Python is interpreted: nothing to build
    test_service "pythonReferenceService" 8099 "python" "pythonFastAPI" \
        ":" "./pythonReferenceService"

    test_service "rustReferenceService" 8100 "rust" "rustActix" \
        "cargo build --release -q" "./target/release/rustReferenceService"

    log_section "All Tests Completed!"
    log_success "Test results are available in: $RESULTS_FOLDER"

    log_section "Generating Comparison Report"
    if "$DOTNET_TESTER_BIN" compare --folder "$RESULTS_FOLDER"; then
        local latest_report
        latest_report=$(find "$RESULTS_FOLDER" -maxdepth 1 -name 'test-report-*-summary.md' | sort | tail -1)
        log_success "Comparison report generated: ${latest_report:-$RESULTS_FOLDER}"
    else
        log_warn "Failed to generate comparison report"
        log_info "You can manually run: \"$DOTNET_TESTER_BIN\" compare --folder \"$RESULTS_FOLDER\""
    fi

    if [ ${#PARTIAL_SERVICES[@]} -gt 0 ]; then
        log_warn "${#PARTIAL_SERVICES[@]} partial run(s), API test aborted:"
        local partial
        for partial in "${PARTIAL_SERVICES[@]}"; do
            log_warn "  - $partial"
        done
    fi

    if [ ${#FAILED_SERVICES[@]} -gt 0 ]; then
        log_error "${#FAILED_SERVICES[@]} failure(s):"
        local failed
        for failed in "${FAILED_SERVICES[@]}"; do
            log_error "  - $failed"
        done
        log_error "Service logs are in /tmp/performancetest-<service>.log; failed services' queues were kept, unbound, for debugging"
        exit 1
    fi
    if [ ${#PARTIAL_SERVICES[@]} -gt 0 ]; then
        exit "$TESTER_EXIT_PARTIAL"
    fi
}

# Run main function
main "$@"
