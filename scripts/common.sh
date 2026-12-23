#!/usr/bin/env bash
################################################################################
# Common Library
#
# Shared functions and utilities for the setup, build and test scripts
#
# Usage (ROOT_DIR is the repository root):
#   source "$ROOT_DIR/scripts/common.sh"
#
#   # Optional: set LOG_FILE to also append every log_* line to a file
#   LOG_FILE="/path/to/logfile.log"
################################################################################

# Color definitions
readonly RED='\033[0;31m'
readonly GREEN='\033[0;32m'
readonly YELLOW='\033[1;33m'
readonly BLUE='\033[0;34m'
readonly NC='\033[0m' # No Color

################################################################################
# Logging Functions
################################################################################

# Logs a message to stdout and optionally to LOG_FILE if set
log() {
    local message="[$(date +'%Y-%m-%d %H:%M:%S')] $1"
    if [[ -n "${LOG_FILE:-}" ]]; then
        echo -e "${GREEN}${message}${NC}" | tee -a "$LOG_FILE"
    else
        echo -e "${GREEN}${message}${NC}"
    fi
}

# Logs an error message
log_error() {
    local message="[$(date +'%Y-%m-%d %H:%M:%S')] ERROR: $1"
    if [[ -n "${LOG_FILE:-}" ]]; then
        echo -e "${RED}${message}${NC}" | tee -a "$LOG_FILE"
    else
        echo -e "${RED}${message}${NC}"
    fi
}

# Logs a warning message
log_warn() {
    local message="[$(date +'%Y-%m-%d %H:%M:%S')] WARNING: $1"
    if [[ -n "${LOG_FILE:-}" ]]; then
        echo -e "${YELLOW}${message}${NC}" | tee -a "$LOG_FILE"
    else
        echo -e "${YELLOW}${message}${NC}"
    fi
}

# Logs an info message
log_info() {
    local message="[$(date +'%Y-%m-%d %H:%M:%S')] INFO: $1"
    if [[ -n "${LOG_FILE:-}" ]]; then
        echo -e "${BLUE}${message}${NC}" | tee -a "$LOG_FILE"
    else
        echo -e "${BLUE}${message}${NC}"
    fi
}

# Logs a success message
log_success() {
    local message="[$(date +'%Y-%m-%d %H:%M:%S')] SUCCESS: $1"
    if [[ -n "${LOG_FILE:-}" ]]; then
        echo -e "${GREEN}${message}${NC}" | tee -a "$LOG_FILE"
    else
        echo -e "${GREEN}${message}${NC}"
    fi
}

# Logs a section header (for visual separation of phases)
log_section() {
    echo ""
    echo -e "${BLUE}========================================${NC}"
    echo -e "${BLUE}$1${NC}"
    echo -e "${BLUE}========================================${NC}"
    echo ""
}

################################################################################
# Helper Functions
################################################################################

# Check if a command exists in PATH
command_exists() {
    command -v "$1" >/dev/null 2>&1
}

# Activate mise and verify it works
activate_mise() {
    # Check if mise is already in PATH
    if ! command_exists mise; then
        # Try common installation location
        if [[ -f "$HOME/.local/bin/mise" ]]; then
            log_info "Adding mise to PATH from $HOME/.local/bin"
            export PATH="$HOME/.local/bin:$PATH"
        else
            log_error "mise not found in PATH or at $HOME/.local/bin/mise!"
            log_error "Please install mise: ./scripts/infrastructure/setup/setup-environment.sh"
            return 1
        fi
    fi

    # Activate mise for current shell
    # Initialize PROMPT_COMMAND to avoid "unbound variable" errors with set -u
    PROMPT_COMMAND="${PROMPT_COMMAND:-}"
    eval "$(mise activate bash)"

    # Verify mise is working
    if ! mise --version &> /dev/null; then
        log_error "mise activation failed!"
        log_error "Try running: eval \"\$(mise activate bash)\""
        return 1
    fi

    return 0
}

################################################################################
# Java Version Management
################################################################################

# Detect installed Java versions via mise
# Sets global variables: JAVA_21_VERSION, JAVA_25_VERSION
detect_java_versions() {
    # '|| true': without a match grep fails, and under 'set -e -o pipefail' a caller would exit silently here
    # Find Java 21 version (look for GraalVM or regular Java 21.* versions)
    # Pattern matches both "java 21.x" and "graalvm-jdk-21.x" formats
    JAVA_21_VERSION=$(mise list java 2>/dev/null | grep -E '(java\s+|graalvm-jdk-)21\.' | head -1 | awk '{print $NF}' || true)

    # Find Java 25 version (look for GraalVM or regular Java 25.* versions)
    # Pattern matches both "java 25.x" and "graalvm-jdk-25.x" formats
    JAVA_25_VERSION=$(mise list java 2>/dev/null | grep -E '(java\s+|graalvm-jdk-)25\.' | head -1 | awk '{print $NF}' || true)

    # Debug: Show what was detected
    if [[ -n "$JAVA_21_VERSION" ]]; then
        log_info "Detected Java 21: $JAVA_21_VERSION"
    else
        log_warn "Java 21 not detected"
    fi

    if [[ -n "$JAVA_25_VERSION" ]]; then
        log_info "Detected Java 25: $JAVA_25_VERSION"
    else
        log_warn "Java 25 not detected"
    fi
}

################################################################################
# Shell Configuration Functions
################################################################################

# Detect the user's default shell type
# Returns: "bash", "zsh", or "unknown"
detect_shell() {
    if [[ "$SHELL" == *"zsh"* ]]; then
        echo "zsh"
    elif [[ "$SHELL" == *"bash"* ]]; then
        echo "bash"
    else
        echo "unknown"
    fi
}

# Get the shell configuration file path
# Usage: get_shell_config_file "bash" -> ~/.bashrc
#        get_shell_config_file "zsh"  -> ~/.zshrc
get_shell_config_file() {
    local shell_type=$1
    case "$shell_type" in
        bash)
            echo "$HOME/.bashrc"
            ;;
        zsh)
            echo "$HOME/.zshrc"
            ;;
        *)
            return 1
            ;;
    esac
}

# Check if mise is configured in a shell config file
# Usage: is_mise_configured_in_shell "bash"
#        is_mise_configured_in_shell "zsh"
is_mise_configured_in_shell() {
    local shell_type=$1
    local config_file
    config_file=$(get_shell_config_file "$shell_type")

    if [[ ! -f "$config_file" ]]; then
        return 1
    fi

    if grep -qF "mise activate $shell_type" "$config_file" 2>/dev/null; then
        return 0
    fi

    return 1
}

# Add configuration lines to a shell config file
# Usage: configure_shell_file "$HOME/.bashrc" "bash"
configure_shell_file() {
    local shell_file=$1
    local shell_type=$2

    # Create file with shebang if it doesn't exist
    if [[ ! -f "$shell_file" ]]; then
        echo "#!/bin/$shell_type" > "$shell_file"
        log_info "Created $shell_file"
    fi

    # Function to add a config line with comment if not present
    add_config_line() {
        local line=$1
        local comment=$2

        if ! grep -qF "$line" "$shell_file" 2>/dev/null; then
            echo "" >> "$shell_file"
            echo "$comment" >> "$shell_file"
            echo "$line" >> "$shell_file"
            return 0
        fi
        return 1
    }

    # Add ~/.local/bin to PATH
    if add_config_line 'export PATH="$HOME/.local/bin:$PATH"' "# Add ~/.local/bin to PATH for mise"; then
        log_info "Added ~/.local/bin to PATH in $shell_file"
    fi

    # Add mise activation
    if add_config_line "eval \"\$(~/.local/bin/mise activate $shell_type)\"" "# mise - polyglot tool version manager"; then
        log_success "Added mise activation to $shell_file"
    fi
}

################################################################################
# Docker
################################################################################

# Run Docker Compose: the plugin (`docker compose`) when it's installed, else the standalone `docker-compose`
# (v1, or v2 installed on its own). Usage: docker_compose -f <file> up -d
docker_compose() {
    if docker compose version >/dev/null 2>&1; then
        docker compose "$@"
    elif command_exists docker-compose; then
        docker-compose "$@"
    else
        log_error "Docker Compose not found: neither 'docker compose' (the plugin) nor 'docker-compose' is installed"
        return 1
    fi
}

# Check that Docker can be used: the CLI, a reachable daemon, and Docker Compose. Explains what to do when not.
check_docker() {
    local wsl=false
    grep -qi microsoft /proc/version 2>/dev/null && wsl=true

    if ! command_exists docker; then
        log_error "Docker is not installed (the docker command was not found)"
        if [[ "$wsl" == "true" ]]; then
            log_error "  In WSL: install Docker Desktop on Windows and turn on Settings > Resources > WSL integration"
            log_error "  for this distribution, or install Docker Engine inside WSL: https://docs.docker.com/engine/install/"
        else
            log_error "  Install Docker Engine: https://docs.docker.com/engine/install/"
        fi
        return 1
    fi

    local error
    if ! error=$(docker info 2>&1 >/dev/null); then
        if grep -qi "permission denied" <<<"$error"; then
            log_error "Docker is installed, but this user may not use it (permission denied on the Docker socket)"
            log_error "  Add yourself to the docker group, then open a new shell: sudo usermod -aG docker \$USER"
        else
            log_error "Docker is installed, but its daemon is not running or not reachable"
            if [[ "$wsl" == "true" ]]; then
                log_error "  In WSL: start Docker Desktop (with WSL integration on for this distribution),"
                log_error "  or start Docker Engine: sudo service docker start"
            else
                log_error "  Start it: sudo systemctl start docker"
            fi
        fi
        return 1
    fi

    if ! docker compose version >/dev/null 2>&1 && ! command_exists docker-compose; then
        log_error "Docker Compose not found: neither 'docker compose' (the plugin) nor 'docker-compose' is installed"
        log_error "  Install the Compose plugin: https://docs.docker.com/compose/install/linux/"
        return 1
    fi
    local compose
    compose=$(docker_compose version --short 2>/dev/null || true)
    [[ -n "$compose" ]] || compose=$(docker_compose version 2>/dev/null | head -n 1 || true)  # v1 has no --short

    log_success "Docker $(docker version --format '{{.Server.Version}}' 2>/dev/null) is running; Docker Compose $compose"
}

# Wait until a container answers a readiness command, run inside it with docker exec.
# Usage: wait_for_ready <timeout_seconds> <container> <command>...
# docker-compose.yml has no healthchecks on purpose (Docker would keep running them during the tests and their CPU
# would count as the container's), so the check runs here, once, until it succeeds.
wait_for_ready() {
    local timeout=$1 container=$2
    shift 2
    local deadline=$((SECONDS + timeout))
    until docker exec "$container" "$@" > /dev/null 2>&1; do
        if (( SECONDS >= deadline )); then
            log_error "$container is not ready after ${timeout}s ($*); see: docker logs $container"
            return 1
        fi
        sleep 2
    done
    log_info "$container is ready"
}

################################################################################
# Infrastructure Hosts
################################################################################

# Where the services and the tester reach PostgreSQL and RabbitMQ: an exported POSTGRES_HOST / RABBITMQ_HOST wins,
# otherwise localhost (docker-compose.yml publishes the ports)
POSTGRES_HOST="${POSTGRES_HOST:-localhost}"
RABBITMQ_HOST="${RABBITMQ_HOST:-localhost}"

# Inside a container (the devcontainer) the published ports aren't on localhost: there the infrastructure is reached
# by container name, once .devcontainer/post-start.sh has joined it to the performance-infra network.
# Sets and exports POSTGRES_HOST and RABBITMQ_HOST.
detect_container_environment() {
    if [[ "$POSTGRES_HOST" == "localhost" && -f /.dockerenv ]] \
        && ! nc -z -w1 localhost 5432 2>/dev/null \
        && nc -z -w1 performancetest-postgres 5432 2>/dev/null; then
        POSTGRES_HOST="performancetest-postgres"
        RABBITMQ_HOST="performancetest-rabbitmq"
    fi
    export POSTGRES_HOST RABBITMQ_HOST
    log_info "Infrastructure hosts: PostgreSQL=$POSTGRES_HOST, RabbitMQ=$RABBITMQ_HOST"
}

################################################################################
# RabbitMQ Queue Management
################################################################################

# Delete a queue from RabbitMQ
# Usage: delete_queue <queue_name> [vhost]
# Returns: 0 on success, 1 on failure (logs warning but does not exit)
delete_queue() {
    local queue_name=$1
    local vhost=${2:-/}
    local container=${RABBITMQ_CONTAINER:-performancetest-rabbitmq}
    local user=${RABBITMQ_USER:-admin}
    local pass=${RABBITMQ_PASSWORD:-admin}

    if [[ -z "$queue_name" ]]; then
        log_warn "delete_queue: missing required argument (queue=$queue_name)"
        return 1
    fi

    log_info "Deleting queue '$queue_name'"

    # rabbitmqadmin 2.x (RabbitMQ 4 images) takes the queue as --name
    local output
    if output=$(docker exec "$container" rabbitmqadmin -u "$user" -p "$pass" -V "$vhost" --non-interactive \
        delete queue --name "$queue_name" 2>&1); then
        log_success "Deleted queue '$queue_name'"
        return 0
    else
        log_warn "Failed to delete queue '$queue_name': ${output:-no output}"
        return 1
    fi
}

# Unbind a queue from every exchange, keeping the queue and its messages (for debugging) but stopping it from
# collecting new ones. The default exchange's implicit binding can't be removed and routes nothing published.
# Usage: unbind_queue <queue_name> [vhost]
# Returns: 0 when every binding was removed, 1 otherwise (logs warning but does not exit)
unbind_queue() {
    local queue_name=$1
    local vhost=${2:-/}
    local container=${RABBITMQ_CONTAINER:-performancetest-rabbitmq}
    local user=${RABBITMQ_USER:-admin}
    local pass=${RABBITMQ_PASSWORD:-admin}

    if [[ -z "$queue_name" ]]; then
        log_warn "unbind_queue: missing required argument (queue=$queue_name)"
        return 1
    fi

    local bindings
    if ! bindings=$(docker exec "$container" rabbitmqctl list_bindings -q --no-table-headers -p "$vhost" \
        source_name destination_kind destination_name routing_key 2>&1); then
        log_warn "Failed to list the bindings of queue '$queue_name': ${bindings:-no output}"
        return 1
    fi

    local status=0 source kind destination routing_key output
    while IFS=$'\t' read -r source kind destination routing_key; do
        [[ -n "$source" && "$kind" == "queue" && "$destination" == "$queue_name" ]] || continue
        if output=$(docker exec "$container" rabbitmqadmin -u "$user" -p "$pass" -V "$vhost" --non-interactive \
            delete binding --source "$source" --destination-type queue --destination "$queue_name" \
            --routing-key "$routing_key" 2>&1); then
            log_info "Unbound queue '$queue_name' from '$source' ($routing_key)"
        else
            log_warn "Failed to unbind queue '$queue_name' from '$source' ($routing_key): ${output:-no output}"
            status=1
        fi
    done <<< "$bindings"
    return $status
}

################################################################################
# End of common.sh
################################################################################
