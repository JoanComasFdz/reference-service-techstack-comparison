#!/bin/bash

################################################################################
# Uninstall Environment Script
#
# Removes mise and every tool it installed (setup-environment.sh), the shell lines
# that activate it, the build artifacts, and optionally the build caches and the
# Docker infrastructure. System packages (git, curl, Docker, ...) are never removed.
#
# Usage: scripts/infrastructure/setup/uninstall-environment.sh [OPTIONS]
#   --non-interactive    Answer yes to every step except deleting the Docker
#                        volumes, which needs an interactive yes
#   --help               Show this help message
################################################################################

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"
source "${ROOT_DIR}/scripts/common.sh"

NON_INTERACTIVE=false
COMPOSE_FILE="${ROOT_DIR}/scripts/infrastructure/docker-compose.yml"

while [[ $# -gt 0 ]]; do
    case $1 in
        --non-interactive) NON_INTERACTIVE=true; shift ;;
        --help) sed -n '4,13p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *) echo "Unknown option: $1"; echo "Use --help for usage information"; exit 1 ;;
    esac
done

# Ask a yes/no question; --non-interactive answers yes
confirm() {
    [[ "$NON_INTERACTIVE" == "true" ]] && return 0
    ask "$1"
}

# Ask a yes/no question that is never answered automatically: --non-interactive answers no
ask() {
    [[ "$NON_INTERACTIVE" == "true" ]] && return 1
    local reply
    while true; do
        read -p "$1 (y/n) " -n 1 -r reply </dev/tty
        echo
        case "$reply" in
            [Yy]) return 0 ;;
            [Nn]) return 1 ;;
            *) echo "  Please answer 'y' or 'n'" ;;
        esac
    done
}

# Removes a directory after asking, showing its size
remove_dir() {
    local dir=$1 description=$2
    [[ -d "$dir" ]] || return 0
    if confirm "Remove $description ($dir, $(du -sh "$dir" 2>/dev/null | cut -f1))?"; then
        rm -rf "$dir"
        log_success "Removed $description"
    fi
}

# mise, every tool it installed (the Rust toolchain too: .mise.toml keeps CARGO_HOME and RUSTUP_HOME in its data
# directory) and the GraalVM JDKs (install-graalvm.sh puts them there), and the shell lines that activate it
uninstall_mise() {
    [[ -e "$HOME/.local/bin/mise" || -d "$HOME/.local/share/mise" ]] || return 0
    confirm "Remove mise and every tool it installed (Java, Maven, Go, Rust, .NET, Bun, Python, k6)?" || return 0

    rm -rf "$HOME/.local/bin/mise" "$HOME/.local/share/mise" "$HOME/.config/mise" "$HOME/.cache/mise"
    [[ "$(uname -s)" == "Darwin" ]] && rm -rf "$HOME/Library/Caches/mise"  # mise's cache on macOS

    # The activation configure_shell_file (common.sh) added; its PATH lines are left alone, as other tools may use them.
    # Written through the backup rather than with sed -i, whose syntax differs between GNU and macOS's BSD sed.
    local config configs=("$HOME/.bashrc" "$HOME/.zshrc")
    [[ "$(uname -s)" == "Darwin" ]] && configs+=("$HOME/.bash_profile")
    for config in "${configs[@]}"; do
        if [[ -f "$config" ]]; then
            cp "$config" "$config.before-uninstall"
            sed -e '/^# mise - polyglot tool version manager$/d' -e '/mise activate/d' "$config.before-uninstall" > "$config"
            log_info "Removed the mise activation from $config (backup: $config.before-uninstall)"
        fi
    done
    log_success "Removed mise and its tools"
}

# Containers always with a confirmation; their volumes (the databases' data) only with an interactive yes
remove_docker_infrastructure() {
    command_exists docker && docker_compose version &>/dev/null || return 0
    [[ -n "$(docker_compose -f "$COMPOSE_FILE" ps -a -q 2>/dev/null)" ]] || return 0
    confirm "Stop and remove the PostgreSQL and RabbitMQ containers (docker compose down)?" || return 0

    if ask "Also delete their volumes? THIS DELETES ALL THEIR DATA"; then
        docker_compose -f "$COMPOSE_FILE" down -v
    else
        docker_compose -f "$COMPOSE_FILE" down
    fi
}

main() {
    echo "This removes mise and the tools setup-environment.sh installed. System packages are kept."
    if [[ "$NON_INTERACTIVE" == "false" ]] && ! ask "Continue?"; then
        exit 0
    fi

    uninstall_mise

    if confirm "Remove the build artifacts (scripts/tools/build/clean-binaries.sh)?"; then
        bash "$ROOT_DIR/scripts/tools/build/clean-binaries.sh" || log_warn "clean-binaries.sh reported an error"
    fi

    remove_dir "$HOME/.m2/repository" "the Maven cache"
    remove_dir "$HOME/.nuget/packages" "the NuGet cache"
    remove_dir "$HOME/.cache/go-build" "the Go build cache"
    remove_dir "$HOME/Library/Caches/go-build" "the Go build cache"  # macOS
    remove_dir "$HOME/go" "the Go packages directory"

    remove_docker_infrastructure

    log_success "Uninstall finished. Open a new terminal (or source your shell config) to drop mise from this one."
    log_info "Reinstall with: scripts/infrastructure/setup/setup-environment.sh"
}

main
