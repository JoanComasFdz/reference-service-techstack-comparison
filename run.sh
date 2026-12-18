#!/bin/bash

# Master Orchestration Script
# This script runs the complete setup and testing pipeline in non-interactive mode:
# 1. Setup environment (mise, SDKs, tools)
# 2. Verify installation
# 3. Build and test every service (run-all-tests.sh builds each one in Release right before testing it)
# 4. Generate comparison report (also run-all-tests.sh)
#
# Usage: ./run.sh [--mise-output summary|steps|full]
#   --mise-output MODE   Passed to setup-environment.sh: how mise install reports progress
#                        (default summary, one line per tool; see setup-environment.sh --help)

set -euo pipefail

# Get script directory; every path below is relative to it, so the script runs from any directory
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

# Not LOG_FILE: common.sh's log_* functions append to LOG_FILE themselves, and the whole output
# already goes to this file through tee below, so every line would be written twice.
RUN_LOG="$SCRIPT_DIR/logs/run-all-setup-test.log"

# Ensure logs directory exists before anything tries to write to it
mkdir -p "$SCRIPT_DIR/logs"

# Source shared library functions
source "$SCRIPT_DIR/scripts/common.sh"

CURRENT_PHASE="Startup"

# Test configuration defaults
EVENTS=20000
DURATION="120s"
NATIVE="--native"
MISE_OUTPUT=summary

while [[ $# -gt 0 ]]; do
    case $1 in
        --mise-output)
            case ${2:-} in
                summary|steps|full) MISE_OUTPUT=$2; shift 2 ;;
                *) echo "--mise-output takes summary, steps or full"; exit 1 ;;
            esac ;;
        --help) sed -n '3,12p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *) echo "Unknown option: $1"; echo "Use --help for usage information"; exit 1 ;;
    esac
done

# Generate timestamp for results folder
TIMESTAMP=$(date +%Y%m%d_%H%M%S)
RESULTS_FOLDER="$SCRIPT_DIR/test-results-${TIMESTAMP}"

# Error handler
error_handler() {
    local exit_code=$?
    log_error "Script failed at phase: $CURRENT_PHASE"
    log_error "Exit code: $exit_code"
    log_info "Check log file for details: $RUN_LOG"
    exit $exit_code
}

trap error_handler ERR

# Main execution
main() {
    # Redirect all output to both console and log file
    exec > >(tee -a "$RUN_LOG") 2>&1

    log_section "MASTER ORCHESTRATION - Complete Setup and Test Pipeline"
    log_info "Configuration:"
    log_info "  Events: $EVENTS"
    log_info "  Duration: $DURATION"
    log_info "  Mode: Native builds"
    log_info "  Results: $RESULTS_FOLDER"
    log_info "  Log file: $RUN_LOG"
    echo ""

    # Docker first: the tests need it, and this fails in seconds rather than after setup
    CURRENT_PHASE="Docker Check"
    log_section "Checking Docker"
    check_docker || exit 1

    # Phase 1: Setup Environment
    CURRENT_PHASE="Environment Setup"
    log_section "Phase 1: $CURRENT_PHASE"
    log_info "Running setup-environment.sh in non-interactive mode..."
    if ./scripts/infrastructure/setup/setup-environment.sh --non-interactive --mise-output "$MISE_OUTPUT"; then
        log_success "Environment setup completed successfully"
    else
        log_error "Environment setup failed"
        exit 1
    fi

    # Activate mise for current script session
    log_info "Activating mise for script session..."
    if ! activate_mise; then
        log_error "Failed to activate mise"
        exit 1
    fi
    log_success "mise activated successfully"

    # Phase 2: Verify Environment
    CURRENT_PHASE="Environment Verification"
    log_section "Phase 2: $CURRENT_PHASE"
    log_info "Running verify-environment.sh..."
    if ./scripts/infrastructure/setup/verify-environment.sh; then
        log_success "Environment verification completed successfully"
    else
        log_error "Environment verification failed"
        exit 1
    fi

    # Phase 3: Build and test every service
    CURRENT_PHASE="Performance Testing"
    log_section "Phase 3: $CURRENT_PHASE"
    log_info "Running run-all-tests.sh..."
    if ./scripts/tools/testing/run-all-tests.sh --events "$EVENTS" --duration "$DURATION" $NATIVE --results-folder "$RESULTS_FOLDER"; then
        log_success "Performance tests completed successfully"
    else
        log_error "Performance tests failed"
        exit 1
    fi

    # Completion
    log_section "ALL PHASES COMPLETED SUCCESSFULLY!"
    log_success "Test results are available in: $RESULTS_FOLDER"
    log_success "Log file: $RUN_LOG"
    echo ""
}

# Run main function
main
