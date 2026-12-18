#!/bin/bash
# Sourced by post-create.sh and post-start.sh.

# A container-local Docker config: the one VS Code may copy from the host can name a credential helper
# (e.g. Windows') that doesn't exist here, and then every pull fails
export DOCKER_CONFIG=/tmp/docker-config
mkdir -p "$DOCKER_CONFIG"
[[ -f "$DOCKER_CONFIG/config.json" ]] || echo '{"auths":{}}' > "$DOCKER_CONFIG/config.json"

FAILED_STEPS=()

# Usage: step <description> <command...>; a failure is recorded and the script goes on
step() {
    local description=$1
    shift
    echo "[$(date '+%H:%M:%S')] $description..."
    if "$@"; then
        echo "  ✓ $description"
    else
        echo "  ⚠ $description failed (exit $?)"
        FAILED_STEPS+=("$description")
    fi
}

# Summary; exits 0 even after failures, so the container still opens
finish() {
    if [[ ${#FAILED_STEPS[@]} -gt 0 ]]; then
        echo "Failed: ${FAILED_STEPS[*]}. Rerun the failed command by hand once its cause is fixed."
    else
        echo "Done."
    fi
}
