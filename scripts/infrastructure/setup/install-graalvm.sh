#!/usr/bin/env bash

# Script to install GraalVM CE builds as additional Java versions in mise
# They go into mise's java installs directory as graalvm-jdk-<version>, the names .mise.toml's java@21 / java@25
# aliases and common.sh's detect_java_versions expect. The build matches the machine: Linux or macOS, x64 or arm64.

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"

# Source shared library
source "${ROOT_DIR}/scripts/common.sh"

MISE_INSTALLS_DIR="$HOME/.local/share/mise/installs/java"

# One temporary directory for every download, removed on exit
TMP_DIR=$(mktemp -d)
trap 'rm -rf "$TMP_DIR"' EXIT

# GraalVM versions to install
# 21.0.2 is the last GraalVM Community build for JDK 21: later JDK 21 updates ship only as Oracle GraalVM, under a
# license that is no longer free. 25.0.2 is the latest Community build for JDK 25.
GRAALVM_21_VERSION="21.0.2"
GRAALVM_25_VERSION="25.0.2"

# The release asset's platform for this machine: linux-x64, linux-aarch64, macos-x64 or macos-aarch64
graalvm_platform() {
    case "$(uname -s)-$(uname -m)" in
        Linux-x86_64) echo "linux-x64" ;;
        Linux-aarch64 | Linux-arm64) echo "linux-aarch64" ;;
        Darwin-x86_64) echo "macos-x64" ;;
        Darwin-arm64) echo "macos-aarch64" ;;
        *) return 1 ;;
    esac
}

graalvm_url() {
    local version=$1 platform=$2
    echo "https://github.com/graalvm/graalvm-ce-builds/releases/download/jdk-${version}/graalvm-community-jdk-${version}_${platform}_bin.tar.gz"
}

install_graalvm() {
    local version=$1
    local download_url=$2
    local install_name="graalvm-jdk-${version}"
    local install_path="${MISE_INSTALLS_DIR}/${install_name}"

    log "Installing GraalVM for JDK ${version}..."

    # Check if already installed
    if [[ -d "$install_path" ]]; then
        log_warn "GraalVM JDK ${version} is already installed at $install_path"
        log "To reinstall, remove the directory first: rm -rf $install_path"
        return 0
    fi

    # Create mise java installs directory if it doesn't exist
    mkdir -p "$MISE_INSTALLS_DIR"

    local archive="${TMP_DIR}/${install_name}.tar.gz"

    log "Downloading GraalVM JDK ${version}..."
    log "URL: $download_url"

    if ! curl -fL -o "$archive" "$download_url"; then
        log_error "Failed to download GraalVM JDK ${version}"
        return 1
    fi

    log "Extracting GraalVM JDK ${version}..."
    local extracted="${TMP_DIR}/${install_name}"
    mkdir -p "$extracted"
    if ! tar -xzf "$archive" -C "$extracted"; then
        log_error "Failed to extract GraalVM JDK ${version}"
        return 1
    fi

    # The JDK home is the archive's top-level directory on Linux, and its Contents/Home on macOS. The install
    # directory holds the JDK home's contents, as mise lays out the JDKs it installs itself on both: mise's java
    # uses <install>/bin and sets JAVA_HOME to <install>.
    local top home
    top=$(find "$extracted" -mindepth 1 -maxdepth 1 -type d | head -n 1)
    home="$top"
    [[ -d "$top/Contents/Home" ]] && home="$top/Contents/Home"
    if [[ -z "$top" ]] || ! mv "$home" "$install_path"; then
        log_error "Failed to install GraalVM JDK ${version} into $install_path"
        rm -rf "$install_path"
        return 1
    fi

    # Verify installation
    if [[ ! -f "${install_path}/bin/java" ]]; then
        log_error "Installation verification failed - java binary not found"
        rm -rf "$install_path"
        return 1
    fi

    # GraalVM Community builds for JDK 21+ ship native-image in bin/ (the gu installer is gone):
    # without it, the download is not the distribution the native builds need
    if [[ ! -f "${install_path}/bin/native-image" ]]; then
        log_error "Installation verification failed - native-image not found in ${install_path}/bin"
        rm -rf "$install_path"
        return 1
    fi

    # A build for another platform is there, but doesn't run
    if ! "${install_path}/bin/java" -version >/dev/null 2>&1; then
        log_error "Installation verification failed - ${install_path}/bin/java doesn't run on this machine"
        rm -rf "$install_path"
        return 1
    fi

    log "✓ GraalVM JDK ${version} installed successfully"
    log "  Location: $install_path"
    log "  Java: $("${install_path}/bin/java" -version 2>&1 | head -n 1)"
    log "  Native Image: Available"

    return 0
}

main() {
    echo "=========================================="
    echo "GraalVM Installation for mise"
    echo "=========================================="
    echo ""
    log "This script will install GraalVM CE builds as additional Java versions"
    log "These will be available in mise as 'graalvm-jdk-21.0.2' and 'graalvm-jdk-25.0.2'"
    echo ""

    # Check if mise is installed
    if ! command_exists mise; then
        log_error "mise is not installed or not in PATH"
        log_error "Please run scripts/infrastructure/setup/setup-environment.sh first"
        exit 1
    fi

    local platform
    if ! platform=$(graalvm_platform); then
        log_error "No GraalVM build for $(uname -s) $(uname -m): only Linux and macOS, on x64 or arm64"
        exit 1
    fi
    log "Platform: $platform"

    # Install GraalVM for JDK 21
    if ! install_graalvm "$GRAALVM_21_VERSION" "$(graalvm_url "$GRAALVM_21_VERSION" "$platform")"; then
        log_error "Failed to install GraalVM JDK 21"
        exit 1
    fi
    echo ""

    # Install GraalVM for JDK 25. Its Community builds stop supporting Intel Macs: there is no macos-x64 one.
    if [[ "$platform" == "macos-x64" ]]; then
        log_warn "⚠️  GraalVM for JDK 25 has no build for Intel Macs (macos-x64): not installed, the Java 25 services are skipped"
    elif ! install_graalvm "$GRAALVM_25_VERSION" "$(graalvm_url "$GRAALVM_25_VERSION" "$platform")"; then
        log_error "Failed to install GraalVM JDK 25"
        exit 1
    fi
    echo ""

    echo "=========================================="
    echo "Installation Complete!"
    echo "=========================================="
    echo ""
    log "GraalVM versions installed successfully"
    log ""
    log "Usage:"
    log "  mise use java@graalvm-jdk-21.0.2    # Switch to GraalVM 21"
    log "  mise use java@graalvm-jdk-25.0.2    # Switch to GraalVM 25"
    log "  mise use java@21                     # Same as graalvm-jdk-21.0.2 (alias in .mise.toml)"
    log "  mise use java@25                     # Same as graalvm-jdk-25.0.2 (alias in .mise.toml)"
    log ""
    log "Aliases configured in .mise.toml:"
    log "  mise use java@graalvm-21            # Alias for GraalVM 21"
    log "  mise use java@graalvm-25            # Alias for GraalVM 25"
    echo ""
}

main "$@"
