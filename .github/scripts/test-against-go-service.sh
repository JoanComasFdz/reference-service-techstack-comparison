#!/usr/bin/env bash
# Runs the performance tester, briefly, against the real Go reference service, and checks its report against what the
# service itself logged (.github/scripts/check_real_service_run.py). The tester's own tests run it against a fake
# service only; this catches a tester that misreads a real one.
#
# Usage, from the repository root, after building the tester's CLI in Release:
#   .github/scripts/test-against-go-service.sh [results folder]
# Needs Docker, Go and k6. Starts PostgreSQL and RabbitMQ from scripts/infrastructure/docker-compose.yml (and leaves
# them running), creates the databases, builds and starts the Go service on 8094, and stops it at the end.
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RESULTS="${1:-$ROOT_DIR/performance-tester-dotnet/go-service-check}"
TESTER="$ROOT_DIR/performance-tester-dotnet/src/PerformanceTester.Cli/bin/Release/net11.0/performance-tester"
# Small and exact: a fixed warmup, so the service's log can be counted.
EVENTS=200
WARMUP=200
WORKERS=1

source "$ROOT_DIR/scripts/common.sh"

docker_compose -f "$ROOT_DIR/scripts/infrastructure/docker-compose.yml" up -d
wait_for_ready 120 performancetest-postgres pg_isready -h 127.0.0.1 -U admin -d postgres
wait_for_ready 120 performancetest-rabbitmq rabbitmq-diagnostics -q ping
docker exec -i performancetest-postgres psql -q -U admin -d postgres < "$ROOT_DIR/scripts/infrastructure/create-databases.sql"

SERVICE_DIR="$(mktemp -d)"
(cd "$ROOT_DIR/implementations/go" && go build -o "$SERVICE_DIR/goReferenceService" .)
"$SERVICE_DIR/goReferenceService" > "$SERVICE_DIR/service.log" 2>&1 &
SERVICE_PID=$!
trap 'kill "$SERVICE_PID" 2>/dev/null || true' EXIT
until grep -q "HTTP server listening" "$SERVICE_DIR/service.log"; do
    if ! kill -0 "$SERVICE_PID" 2>/dev/null; then
        cat "$SERVICE_DIR/service.log"
        log_error "The Go service exited before it was ready"
        exit 1
    fi
    sleep 1
done

rm -rf "$RESULTS"
"$TESTER" test --port 8094 --database go_db \
    --events "$EVENTS" --api-duration 2s --api-workers "$WORKERS" \
    --warmup-events "$WARMUP" --warmup-api-calls "$WARMUP" --warmup-fixed \
    --rabbitmq-container performancetest-rabbitmq --postgres-container performancetest-postgres \
    --results-folder "$RESULTS"

kill "$SERVICE_PID"
wait "$SERVICE_PID" 2>/dev/null || true
cp "$SERVICE_DIR/service.log" "$RESULTS/go-service.log"
python3 -I "$ROOT_DIR/.github/scripts/check_real_service_run.py" "$RESULTS" "$RESULTS/go-service.log" goReferenceService
