#!/bin/bash

################################################################################
# Test All Builds Script
#
# Attempts to compile/build all implementations to verify they work.
# This is a quick sanity check that the environment is properly configured.
#
# Usage: ./scripts/tools/build/test-all-builds.sh [OPTIONS]
#   --verbose       Show detailed build output
#   --stop-on-error Stop at first failure
#   --help          Show this help message
################################################################################

set +e  # Don't exit on error - we want to test all implementations

# Configuration
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"
LOG_FILE="${ROOT_DIR}/logs/test-all-builds.log"  # Build output goes here; common.sh's log_* lines too
mkdir -p "$(dirname "$LOG_FILE")"
: > "$LOG_FILE"

source "${ROOT_DIR}/scripts/common.sh"

VERBOSE=false
STOP_ON_ERROR=false
PASSED=0
FAILED=0

# Parse command line arguments
while [[ $# -gt 0 ]]; do
    case $1 in
        --verbose)
            VERBOSE=true
            shift
            ;;
        --stop-on-error)
            STOP_ON_ERROR=true
            shift
            ;;
        --help)
            sed -n '4,12p' "$0" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "Unknown option: $1"
            echo "Use --help for usage information"
            exit 1
            ;;
    esac
done

# Activate mise using shared library function
if ! activate_mise; then
    log_error "Failed to activate mise"
    exit 1
fi

# Detect Java versions using shared library function
detect_java_versions
JAVA_21=(mise exec "java@$JAVA_21_VERSION" --)
JAVA_25=(mise exec "java@$JAVA_25_VERSION" --)

# Build one implementation and record the result.
# Usage: check_build <label> <implementation_dir> <command...>
# The command runs in implementations/<implementation_dir>; its output goes to the log unless --verbose.
check_build() {
    local label=$1
    local dir="$ROOT_DIR/implementations/$2"
    shift 2

    log_info "Testing $label..."
    if [[ "$VERBOSE" == "true" ]]; then
        (cd "$dir" && "$@")
    else
        (cd "$dir" && "$@") >> "$LOG_FILE" 2>&1
    fi
    local status=$?

    printf "%-35s " "$label"
    if [[ $status -eq 0 ]]; then
        echo -e "[${GREEN}✓ PASS${NC}]"
        PASSED=$((PASSED + 1))
    else
        echo -e "[${RED}✗ FAIL${NC}]"
        FAILED=$((FAILED + 1))
        if [[ "$STOP_ON_ERROR" == "true" ]]; then
            log_error "Build failed. Check $LOG_FILE for details."
            exit 1
        fi
    fi
}

# Summary report
print_summary() {
    echo ""
    echo "═══════════════════════════════════════════════════════════"
    echo "Build Test Summary"
    echo "═══════════════════════════════════════════════════════════"
    echo ""

    local total=$((PASSED + FAILED))

    echo -e "Total Implementations: $total"
    echo -e "  ${GREEN}✓ Passed:${NC}  $PASSED"
    echo -e "  ${RED}✗ Failed:${NC}  $FAILED"
    echo ""

    if [[ $FAILED -eq 0 && $PASSED -gt 0 ]]; then
        echo -e "${GREEN}✓ All implementations build successfully!${NC}"
        echo ""
        echo "Your environment is ready. Next steps:"
        echo "  1. Run performance tests: ./scripts/tools/testing/run-all-tests.sh"
        return 0
    else
        echo -e "${RED}✗ Some implementations failed to build.${NC}"
        echo ""
        echo "Check the log file for details: $LOG_FILE"
        echo ""
        echo "Troubleshooting:"
        echo "  1. Run ./scripts/infrastructure/setup/verify-environment.sh to check tool installations"
        echo "  2. Ensure all required tools are installed: ./scripts/infrastructure/setup/setup-environment.sh"
        echo "  3. Check the log file for specific error messages"
        return 1
    fi
}

# Main test flow
main() {
    echo ""
    echo "╔════════════════════════════════════════════════════════════╗"
    echo "║  Reference Service Tech Stack Comparison (mise)            ║"
    echo "║  Build Test Suite                                          ║"
    echo "╚════════════════════════════════════════════════════════════╝"
    echo ""

    echo "Build testing started at $(date)" >> "$LOG_FILE"
    log "Log file: $LOG_FILE"
    echo ""

    log "Testing all implementations..."
    echo ""
    echo "Build Results:"
    echo "-------------"

    # Event libraries first: the Java implementations depend on them
    check_build "Java 21 Event Library (java21.events)" java21.events "${JAVA_21[@]}" mvn clean install
    check_build "Java 25 Event Library (java25.events)" java25.events "${JAVA_25[@]}" mvn clean install
    echo ""

    check_build "Java 21 Spring Boot (JVM)"     java21springboot      "${JAVA_21[@]}" mvn clean compile
    check_build "Java 21 Spring Boot (GraalVM)" java21springbootgraal "${JAVA_21[@]}" mvn clean compile
    check_build "Java 21 Quarkus (GraalVM)"     java21quarkusgraal    "${JAVA_21[@]}" mvn clean compile
    check_build "Java 21 Spring Boot jOOQ (JVM)"     java21springbootjooq      "${JAVA_21[@]}" mvn clean compile
    check_build "Java 21 Spring Boot jOOQ (GraalVM)" java21springbootgraaljooq "${JAVA_21[@]}" mvn clean compile
    check_build "Java 25 Spring Boot (JVM)"     java25springboot      "${JAVA_25[@]}" mvn clean compile
    check_build "Java 25 Spring Boot (GraalVM)" java25springbootgraal "${JAVA_25[@]}" mvn clean compile
    check_build "Java 25 Quarkus (GraalVM)"     java25quarkusgraal    "${JAVA_25[@]}" mvn clean compile
    check_build "Java 25 Spring Boot jOOQ (JVM)"     java25springbootjooq      "${JAVA_25[@]}" mvn clean compile
    check_build "Java 25 Spring Boot jOOQ (GraalVM)" java25springbootgraaljooq "${JAVA_25[@]}" mvn clean compile

    # .NET: a JIT implementation per version, a Native AOT one where it exists (.NET 7 has none),
    # and their Dapper twins
    local v
    for v in 7 8 9 10 11; do
        check_build ".NET $v (JIT)" "dotnet$v" dotnet build
        if [[ -d "$ROOT_DIR/implementations/dotnet${v}aot" ]]; then
            check_build ".NET $v AOT" "dotnet${v}aot" dotnet build
        fi
        if [[ -d "$ROOT_DIR/implementations/dotnet${v}dapper" ]]; then
            check_build ".NET $v Dapper (JIT)" "dotnet${v}dapper" dotnet build
        fi
        if [[ -d "$ROOT_DIR/implementations/dotnet${v}aotdapper" ]]; then
            check_build ".NET $v Dapper AOT" "dotnet${v}aotdapper" dotnet build
        fi
    done

    check_build "Go"             go     go build
    check_build "Rust"           rust   cargo check
    check_build "Python 3"       python python3 -m py_compile main.py models.py
    check_build "Bun/TypeScript" bun    sh -c 'bun install && bunx tsc --noEmit'

    print_summary
}

# Run main function
main
exit $?
