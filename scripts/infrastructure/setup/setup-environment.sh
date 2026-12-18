#!/bin/bash

################################################################################
# Setup Environment Script
#
# Installs mise and every tool the project needs: the versions are in .mise.toml
# (Maven, Go, Rust, .NET 7-11, Bun, Python, k6), plus the GraalVM JDKs 21 and 25
# (install-graalvm.sh) and the Python reference service's packages. Runs on
# Ubuntu/Debian (prerequisites through apt) and macOS (the Xcode Command Line Tools).
#
# Usage: scripts/infrastructure/setup/setup-environment.sh [OPTIONS]
#   --non-interactive    Skip prompts, install everything
#   --mise-output MODE   How mise install reports progress (the log always gets all of it):
#                          summary  one line per installed tool, tools install in parallel (default)
#                          steps    each install step, tools install one at a time (mise --raw)
#                          full     mise's progress block, reprinted every 3s
#   --help               Show this help message
################################################################################

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"
LOG_FILE="${ROOT_DIR}/logs/setup-environment.log"

source "${ROOT_DIR}/scripts/common.sh"

NON_INTERACTIVE=false
MISE_OUTPUT=summary
MISE_INSTALL_PATH="$HOME/.local/bin/mise"
FAILED_INSTALLS=()

while [[ $# -gt 0 ]]; do
    case $1 in
        --non-interactive) NON_INTERACTIVE=true; shift ;;
        --mise-output)
            case ${2:-} in
                summary|steps|full) MISE_OUTPUT=$2; shift 2 ;;
                *) echo "--mise-output takes summary, steps or full"; exit 1 ;;
            esac ;;
        --help) sed -n '4,16p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
        *) echo "Unknown option: $1"; echo "Use --help for usage information"; exit 1 ;;
    esac
done

# Ask a yes/no question; --non-interactive answers yes
confirm() {
    [[ "$NON_INTERACTIVE" == "true" ]] && return 0
    read -p "$1 (y/n) " -n 1 -r
    echo
    [[ $REPLY =~ ^[Yy]$ ]]
}

# Runs one installation step; a failure is recorded for the summary and the setup goes on
step() {
    local name=$1
    shift
    log "$name..."
    if "$@"; then
        log_success "$name"
    else
        log_error "$name failed (details: $LOG_FILE)"
        FAILED_INSTALLS+=("$name")
    fi
}

is_macos() { [[ "$(uname -s)" == "Darwin" ]]; }

check_os() {
    if is_macos; then
        log "Detected OS: macOS $(sw_vers -productVersion 2>/dev/null) ($(uname -m))"
        return
    fi
    # shellcheck source=/dev/null
    source /etc/os-release 2>/dev/null || { log_error "Cannot detect the OS; this script is for Ubuntu/Debian"; exit 1; }
    if [[ "$ID" != "ubuntu" && "$ID" != "debian" ]]; then
        log_warn "Detected OS: $ID. This script is written for Ubuntu/Debian."
        confirm "Continue anyway?" || exit 1
    fi
    log "Detected OS: $PRETTY_NAME"
}

# clang and zlib1g-dev: .NET Native AOT (implementations/dotnet<v>aot) links with them
# libicu-dev: pulls in the release's libicu<NN>, which every dotnet command needs (it aborts with
# "Couldn't find a valid ICU package" without it); the package name carries the ICU version, so name -dev
install_prerequisites() {
    if is_macos; then
        install_macos_prerequisites
        return
    fi
    sudo apt-get update >> "$LOG_FILE" 2>&1 &&
        sudo apt-get install -y build-essential curl wget unzip zip ca-certificates clang zlib1g-dev libicu-dev git pkg-config libssl-dev \
            >> "$LOG_FILE" 2>&1
}

# The Xcode Command Line Tools: clang, the linker and the macOS SDK for the native builds (.NET Native AOT, GraalVM
# native-image, Rust), and git and make. curl, tar, unzip and lsof come with macOS.
install_macos_prerequisites() {
    if xcode-select -p >/dev/null 2>&1; then
        log_info "Xcode Command Line Tools: $(xcode-select -p)"
        return 0
    fi
    log_warn "The Xcode Command Line Tools are not installed: opening their installer"
    xcode-select --install >> "$LOG_FILE" 2>&1 || true
    log_error "Finish the installation in the window that opened, then run this script again"
    return 1
}

install_mise() {
    export PATH="$HOME/.local/bin:$PATH"  # where mise.run installs it, so an earlier install is found
    # An installed mise is kept unless the user asks to reinstall it: --non-interactive (run.sh) must not
    # re-download it on every run
    if command_exists mise && { [[ "$NON_INTERACTIVE" == "true" ]] \
        || ! confirm "mise $(mise --version | awk '{print $1}') is already installed. Reinstall it?"; }; then
        log_info "Using the installed mise"
    else
        curl -fsSL https://mise.run | sh >> "$LOG_FILE" 2>&1 || return 1
        [[ -x "$MISE_INSTALL_PATH" ]] || { log_error "mise binary not found at $MISE_INSTALL_PATH"; return 1; }
    fi

    # New shells activate mise (adds ~/.local/bin to PATH and `mise activate`)
    if is_macos; then
        # zsh is macOS's default shell. Its terminals open bash as a login shell, which reads ~/.bash_profile
        # (not ~/.bashrc): that one is configured when it exists, so a ~/.profile isn't shadowed by a new one.
        configure_shell_file "$HOME/.zshrc" "zsh"
        if [[ -f "$HOME/.bash_profile" ]]; then
            configure_shell_file "$HOME/.bash_profile" "bash"
        fi
    else
        configure_shell_file "$HOME/.bashrc" "bash"
        if [[ -f "$HOME/.zshrc" ]]; then
            configure_shell_file "$HOME/.zshrc" "zsh"
        fi
    fi

    eval "$(mise activate bash)"
}

# mise redraws its progress block in place only on a terminal. Its output goes through tee here
# (and run.sh tees everything), so each redraw would print a new block: --mise-output picks
# what reaches the console. The log always gets mise's whole output.
run_mise_install() {
    case $MISE_OUTPUT in
        full) mise install 2>&1 | tee -a "$LOG_FILE" ;;
        steps) mise install --raw 2>&1 | tee -a "$LOG_FILE" ;;
        # sed, not grep: a run with nothing to install prints nothing, and grep would fail on it
        summary) mise install 2>&1 | tee -a "$LOG_FILE" \
            | sed -u -n -E '/by @jdx|✓|✗|WARN|ERROR|· installed/p' ;;
    esac
}

# Every tool .mise.toml lists
install_mise_tools() {
    cd "$ROOT_DIR" || return 1
    mise trust "$ROOT_DIR" >> "$LOG_FILE" 2>&1 || return 1
    log_info "Running mise install (10-15 minutes on a fresh machine)..."
    if ! run_mise_install; then
        log_error "Missing tools:"
        mise ls --missing 2>&1 | tee -a "$LOG_FILE"
        return 1
    fi
}

install_graalvm() {
    "$SCRIPT_DIR/install-graalvm.sh" 2>&1 | tee -a "$LOG_FILE"
}

# The Python reference service's packages, into mise's Python (the one its wrapper runs)
install_python_packages() {
    cd "$ROOT_DIR" || return 1
    mise exec python -- python -m pip install -q -r "$ROOT_DIR/implementations/python/requirements.txt" >> "$LOG_FILE" 2>&1
}

print_summary() {
    echo ""
    if [[ ${#FAILED_INSTALLS[@]} -gt 0 ]]; then
        log_error "Failed (${#FAILED_INSTALLS[@]}): ${FAILED_INSTALLS[*]}"
        echo "Check $LOG_FILE, then run this script again or install the failed parts manually."
        return
    fi

    log_success "Everything is installed."
    local config_file
    config_file=$(get_shell_config_file "$(detect_shell)") || config_file=$(get_shell_config_file bash)
    cat <<EOF

Next steps:
  1. Activate mise in this terminal: source $config_file   (new terminals activate it themselves)
  2. Verify the installation:        scripts/infrastructure/setup/verify-environment.sh
  3. Check that every service builds: scripts/tools/build/test-all-builds.sh
  4. Run a quick performance test:   scripts/tools/testing/run-all-tests.sh --events 100 --duration 5s

Java versions: mise exec java@21 -- mvn package   |   mise exec java@25 -- java -version
EOF
}

main() {
    mkdir -p "$(dirname "$LOG_FILE")"
    : > "$LOG_FILE"
    echo "mise environment setup (log: $LOG_FILE)"
    check_os
    confirm "Proceed with installation?" || { echo "Installation cancelled."; exit 0; }

    install_prerequisites || { log_error "Failed to install the system prerequisites"; exit 1; }
    install_mise || { log_error "Failed to install mise; cannot continue"; exit 1; }

    step "Installing the mise tools (.mise.toml)" install_mise_tools
    step "Installing the GraalVM JDKs 21 and 25" install_graalvm
    step "Installing the Python service's packages" install_python_packages

    print_summary
    [[ ${#FAILED_INSTALLS[@]} -eq 0 ]]
}

main
