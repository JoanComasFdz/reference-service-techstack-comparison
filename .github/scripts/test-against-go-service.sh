#!/usr/bin/env bash
# Runs the performance tester, briefly, against the real Go reference service, and checks its report against what the
# service itself logged (.github/scripts/check_real_service_run.py). The tester's own tests run it against a fake
# service only; this catches a tester that misreads a real one.
#
# Usage, from the repository root, after building the tester's CLI in Release:
#   .github/scripts/test-against-go-service.sh [results folder]
# Needs Docker, Go and k6. Starts PostgreSQL and RabbitMQ from scripts/infrastructure/docker-compose.yml (and leaves
# them running); the tester, from the Go service's profile, creates its database, builds and starts it on 8094, and
# stops it at the end.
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

rm -rf "$RESULTS"
# The profile has the tester create go_db, build the service, start it on 8094, wait for its ready line and stop it
# at the end; the service's output goes to service-*.log in the results folder.
"$TESTER" test --profile "$ROOT_DIR/implementations/go/performance-profile.yaml" --port 8094 --database go_db \
    --events "$EVENTS" --api-duration 2s --api-workers "$WORKERS" \
    --warmup-events "$WARMUP" --warmup-api-calls "$WARMUP" --warmup-fixed \
    --rabbitmq-container performancetest-rabbitmq --postgres-container performancetest-postgres \
    --results-folder "$RESULTS"

SERVICE_LOG="$(ls "$RESULTS"/service-*.log)"
python3 -I "$ROOT_DIR/.github/scripts/check_real_service_run.py" "$RESULTS" "$SERVICE_LOG" goReferenceService
