#!/usr/bin/env bash
# verify-environment.sh
# Verifies that all required tools and infrastructure are properly installed

set -euo pipefail

# Get script directory
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"

# Source shared library (for colors and common functions)
source "${ROOT_DIR}/scripts/common.sh"

# mise resolves tool versions and the java@21 / java@25 aliases from .mise.toml in the
# current directory: run every check from the repository root, wherever the script is called from
cd "$ROOT_DIR"

# Activate mise for this script if mise is available
if command_exists mise; then
    # Initialize PROMPT_COMMAND to avoid "unbound variable" errors with set -u
    PROMPT_COMMAND="${PROMPT_COMMAND:-}"
    eval "$(mise activate bash)"
fi

# Status counters
PASSED=0
FAILED=0
WARNINGS=0

# Print functions
print_header() {
    echo -e "${BLUE}======================================${NC}"
    echo -e "${BLUE}$1${NC}"
    echo -e "${BLUE}======================================${NC}"
}

print_subheader() {
    echo -e "\n${BLUE}--- $1 ---${NC}"
}

print_success() {
    echo -e "${GREEN}✓${NC} $1"
    PASSED=$((PASSED + 1))
}

print_failure() {
    echo -e "${RED}✗${NC} $1"
    FAILED=$((FAILED + 1))
}

print_warning() {
    echo -e "${YELLOW}⚠${NC} $1"
    WARNINGS=$((WARNINGS + 1))
}

print_info() {
    echo -e "  $1"
}

# Function to check if mise is installed
check_mise_installed() {
    print_subheader "Checking mise Installation"

    if command -v mise &> /dev/null; then
        MISE_VERSION=$(mise --version 2>/dev/null || echo "unknown")
        print_success "mise is installed: $MISE_VERSION"

        # Check if version is recent enough (2024.1.0+)
        MISE_YEAR=$(echo "$MISE_VERSION" | cut -d. -f1)
        if [[ "$MISE_YEAR" -ge 2024 ]]; then
            print_success "mise version is recent enough (>= 2024.1.0)"
        else
            print_warning "mise version may be outdated. Recommended: 2024.1.0+"
        fi

        # Check mise location
        MISE_PATH=$(which mise)
        print_info "Location: $MISE_PATH"
    else
        print_failure "mise is not installed"
        print_info "Install with: curl https://mise.run | sh"
        print_info "Or run: scripts/infrastructure/setup/setup-environment.sh"
    fi
    return 0
}

# Function to check a specific tool version
check_tool_version() {
    local tool_name=$1
    local check_command=$2

    if command -v "$tool_name" &> /dev/null; then
        ACTUAL_VERSION=$($check_command 2>&1 || echo "unknown")
        print_success "$tool_name is installed: $ACTUAL_VERSION"
    else
        print_failure "$tool_name is not found in PATH"
    fi
    return 0
}

# Function to check all mise-managed tools
check_mise_tools() {
    print_subheader "Checking mise-managed Tools"

    # First, show what mise thinks is installed
    if command -v mise &> /dev/null; then
        print_info "Installed tools via mise:"
        local mise_output
        mise_output=$(mise list --current 2>/dev/null || true)
        if [[ -n "$mise_output" ]]; then
            while IFS= read -r line; do
                print_info "  $line"
            done <<< "$mise_output"
        fi
        echo ""
    fi

    # Check Java 21 (via GraalVM) - Test version switching
    print_info "Checking Java 21 (provided by GraalVM)..."
    if grep -qE "(java\s+|graalvm-jdk-)21\." <<<"$(mise list java 2>/dev/null)"; then
        # Test that we can actually switch to and use Java 21
        if JAVA_21_VERSION=$(mise exec java@21 -- java -version 2>&1 | head -1); then
            print_success "Java 21 is available and functional via mise"
            print_info "Version: $JAVA_21_VERSION"

            # Test native-image for Java 21
            if mise exec java@21 -- native-image --version &> /dev/null; then
                NATIVE_IMAGE_21=$(mise exec java@21 -- native-image --version 2>&1 | head -1)
                print_success "native-image is available: $NATIVE_IMAGE_21"
            else
                print_warning "native-image may not be available in Java 21"
            fi

            # Test javac
            if mise exec java@21 -- javac -version &> /dev/null; then
                print_success "javac (Java compiler) is available"
            else
                print_warning "javac may not be available in Java 21"
            fi
        else
            print_failure "Java 21 is installed but cannot be executed"
            print_info "Try: mise use java@21 && java -version"
        fi
    else
        print_failure "Java 21 is not installed via mise"
        print_info "Install GraalVM 21: scripts/infrastructure/setup/install-graalvm.sh"
    fi

    # Check Java 25 (via GraalVM) - Test version switching
    print_info "Checking Java 25 (provided by GraalVM)..."
    if grep -qE "(java\s+|graalvm-jdk-)25\." <<<"$(mise list java 2>/dev/null)"; then
        # Test that we can actually switch to and use Java 25
        if JAVA_25_VERSION=$(mise exec java@25 -- java -version 2>&1 | head -1); then
            print_success "Java 25 is available and functional via mise"
            print_info "Version: $JAVA_25_VERSION"

            # Test native-image for Java 25
            if mise exec java@25 -- native-image --version &> /dev/null; then
                NATIVE_IMAGE_25=$(mise exec java@25 -- native-image --version 2>&1 | head -1)
                print_success "native-image is available: $NATIVE_IMAGE_25"
            else
                print_warning "native-image may not be available in Java 25"
            fi

            # Test javac
            if mise exec java@25 -- javac -version &> /dev/null; then
                print_success "javac (Java compiler) is available"
            else
                print_warning "javac may not be available in Java 25"
            fi
        else
            print_failure "Java 25 is installed but cannot be executed"
            print_info "Try: mise use java@25 && java -version"
        fi
    else
        print_failure "Java 25 is not installed via mise"
        print_info "Install GraalVM 25: scripts/infrastructure/setup/install-graalvm.sh"
    fi

    # Check Maven
    print_info "Checking Maven..."
    if grep -q "maven" <<<"$(mise list maven 2>/dev/null)"; then
        check_tool_version "mvn" "mvn --version"
    else
        print_failure "Maven is not installed via mise"
        print_info "Install with: mise install maven@3.10.3"
    fi

    # Check Go
    print_info "Checking Go..."
    if grep -q "go" <<<"$(mise list go 2>/dev/null)"; then
        check_tool_version "go" "go version"
    else
        print_failure "Go is not installed via mise"
        print_info "Install with: mise install go@1.23.12"
    fi

    # Check Rust
    print_info "Checking Rust..."
    if grep -q "rust" <<<"$(mise list rust 2>/dev/null)"; then
        # Test that we can actually use Rust via mise
        if RUST_VERSION=$(mise exec rust@latest -- rustc --version 2>&1); then
            print_success "rustc is available via mise: $RUST_VERSION"
        else
            print_failure "Rust is installed but cannot be executed"
        fi

        # Check cargo
        if mise exec rust@latest -- cargo --version &> /dev/null; then
            print_success "cargo is available"
        fi
    else
        print_failure "Rust is not installed via mise"
        print_info "Install with: mise install rust@stable"
    fi

    # Check Python
    print_info "Checking Python 3.13+..."
    if grep -q "python" <<<"$(mise list python 2>/dev/null)"; then
        check_tool_version "python3" "python3 --version"

        # Check pip via mise's Python
        if mise exec python -- python -c "import pip" &> /dev/null; then
            print_success "pip is available"

            # Check for Python service required packages
            # Use mise exec python (not @latest) to use version from .mise.toml
            print_info "Checking Python service packages..."
            for pkg in fastapi uvicorn psycopg sqlalchemy pika setproctitle; do
                if mise exec python -- python -c "import $pkg" &> /dev/null; then
                    print_success "$pkg is installed"
                else
                    print_warning "$pkg is not installed"
                    print_info "Install with: mise exec python -- python -m pip install -r implementations/python/requirements.txt"
                fi
            done
        else
            print_warning "pip is not available"
        fi
    else
        print_failure "Python is not installed via mise"
        print_info "Install with: mise install python@3.13.18"
    fi

    # Check Bun
    print_info "Checking Bun..."
    if grep -q "bun" <<<"$(mise list bun 2>/dev/null)"; then
        check_tool_version "bun" "bun --version"
    else
        print_failure "Bun is not installed via mise"
        print_info "Install with: mise install bun@1.4.5"
    fi

    # Check .NET (managed by mise)
    # One SDK per benchmarked .NET version (implementations/dotnet<v>*); SDK 11 also builds performance-tester-dotnet
    local dotnet_majors="7 8 9 10 11"
    print_info "Checking .NET SDKs $dotnet_majors..."
    if command -v dotnet &> /dev/null; then
        local sdks
        sdks=$(dotnet --list-sdks 2>/dev/null)
        local major
        for major in $dotnet_majors; do
            local sdk_version
            sdk_version=$(echo "$sdks" | awk '{print $1}' | grep "^${major}\." | tail -1)
            if [[ -n "$sdk_version" ]]; then
                print_success ".NET SDK ${major} is installed: $sdk_version"
            else
                print_failure ".NET SDK ${major} is not installed"
                print_info "Install with: mise install (see dotnet in .mise.toml)"
            fi
        done
    else
        print_failure ".NET is not installed"
        print_info "Install with: mise install (see dotnet in .mise.toml)"
    fi
}

# Function to test mise runtime management
check_mise_runtime_management() {
    print_subheader "Testing mise Runtime Management"

    # Test Java 21 runtime via mise
    print_info "Testing Java 21 runtime management..."
    if grep -qE "(java\s+|graalvm-jdk-)21\." <<<"$(mise list java 2>/dev/null)"; then
        # Test that mise can set JAVA_HOME and run Java 21
        local java21_home
        java21_home=$(mise exec java@21 -- bash -c 'echo $JAVA_HOME' 2>/dev/null)
        if [[ -n "$java21_home" ]] && [[ -d "$java21_home" ]]; then
            print_success "mise correctly manages JAVA_HOME for Java 21: $java21_home"
        else
            print_failure "mise cannot set JAVA_HOME for Java 21"
        fi

        # Test that native-image works
        if mise exec java@21 -- bash -c 'which native-image' &> /dev/null; then
            print_success "mise provides native-image for Java 21"
        else
            print_failure "mise cannot provide native-image for Java 21"
        fi
    fi

    # Test Java 25 runtime via mise
    print_info "Testing Java 25 runtime management..."
    if grep -qE "(java\s+|graalvm-jdk-)25\." <<<"$(mise list java 2>/dev/null)"; then
        # Test that mise can set JAVA_HOME and run Java 25
        local java25_home
        java25_home=$(mise exec java@25 -- bash -c 'echo $JAVA_HOME' 2>/dev/null)
        if [[ -n "$java25_home" ]] && [[ -d "$java25_home" ]]; then
            print_success "mise correctly manages JAVA_HOME for Java 25: $java25_home"
        else
            print_failure "mise cannot set JAVA_HOME for Java 25"
        fi

        # Test that native-image works
        if mise exec java@25 -- bash -c 'which native-image' &> /dev/null; then
            print_success "mise provides native-image for Java 25"
        else
            print_failure "mise cannot provide native-image for Java 25"
        fi
    fi

    # Test Go runtime management
    print_info "Testing Go runtime management..."
    if grep -q "go" <<<"$(mise list go 2>/dev/null)"; then
        local gopath
        gopath=$(mise exec go@latest -- bash -c 'echo $GOPATH' 2>/dev/null)
        if [[ -n "$gopath" ]]; then
            print_success "mise correctly manages GOPATH: $gopath"
        else
            print_info "GOPATH not set by mise (using Go default: ~/go)"
        fi
    fi

    # Test .NET runtime management
    print_info "Testing .NET runtime management..."
    if command -v dotnet &> /dev/null; then
        local dotnet_root="${DOTNET_ROOT:-}"
        if [[ -n "$dotnet_root" ]] && [[ -d "$dotnet_root" ]]; then
            if grep -q "dotnet" <<<"$(mise list dotnet 2>/dev/null)"; then
                print_success "DOTNET_ROOT: $dotnet_root (mise)"
            else
                print_success "DOTNET_ROOT: $dotnet_root (system)"
            fi
        else
            print_info "DOTNET_ROOT not explicitly set (using default)"
        fi
    fi

    # Test Rust runtime management
    print_info "Testing Rust runtime management..."
    if grep -q "rust" <<<"$(mise list rust 2>/dev/null)"; then
        local cargo_home
        cargo_home=$(mise exec rust@latest -- bash -c 'echo $CARGO_HOME' 2>/dev/null)
        if [[ -n "$cargo_home" ]] && [[ -d "$cargo_home" ]]; then
            print_success "mise correctly manages CARGO_HOME: $cargo_home"
        else
            print_info "CARGO_HOME not explicitly set (using Rust default: ~/.cargo)"
        fi
    fi

    # Test Python runtime management
    print_info "Testing Python runtime management..."
    if grep -q "python" <<<"$(mise list python 2>/dev/null)"; then
        # Test that mise provides Python with packages
        if mise exec python -- python -c "import sys; print(sys.executable)" &> /dev/null; then
            local python_path
            python_path=$(mise exec python -- python -c "import sys; print(sys.executable)" 2>/dev/null)
            print_success "mise correctly manages Python runtime: $python_path"
        else
            print_failure "mise cannot provide Python runtime"
        fi
    fi
}

# Function to check system packages (not managed by mise)
check_system_packages() {
    print_subheader "Checking System Packages"

    # Check k6 (must be installed separately)
    print_info "Checking k6..."
    if command -v k6 &> /dev/null; then
        K6_VERSION=$(k6 version 2>&1 | head -1 || echo "unknown")
        print_success "k6 is installed: $K6_VERSION"
    else
        print_failure "k6 is not installed"
        print_info "Install with: sudo snap install k6"
        print_info "Or see: https://k6.io/docs/getting-started/installation/"
    fi

    # Check Docker
    print_info "Checking Docker..."
    if command -v docker &> /dev/null; then
        DOCKER_VERSION=$(docker --version 2>&1 || echo "unknown")
        print_success "Docker is installed: $DOCKER_VERSION"

        # Check if Docker daemon is running
        if docker ps &> /dev/null; then
            print_success "Docker daemon is running"
        else
            print_warning "Docker daemon is not running or not accessible"
            print_info "Start with: sudo systemctl start docker"
        fi
    else
        print_failure "Docker is not installed"
        print_info "Install from: https://docs.docker.com/engine/install/"
    fi

    # Check Docker Compose
    # The scripts call the v2 plugin (docker compose); the standalone v1 docker-compose is not enough
    print_info "Checking Docker Compose (v2 plugin)..."
    if docker compose version &> /dev/null; then
        COMPOSE_VERSION=$(docker compose version 2>&1 || echo "unknown")
        print_success "docker compose (plugin) is installed: $COMPOSE_VERSION"
    else
        print_failure "Docker Compose v2 (docker compose) is not installed"
        print_info "Install from: https://docs.docker.com/compose/install/"
    fi
}

# Function to print summary
print_summary() {
    echo ""
    print_header "Verification Summary"

    echo -e "${GREEN}Passed:${NC} $PASSED"
    echo -e "${RED}Failed:${NC} $FAILED"
    echo -e "${YELLOW}Warnings:${NC} $WARNINGS"

    echo ""

    if [[ $FAILED -eq 0 ]]; then
        echo -e "${GREEN}✓ All critical checks passed!${NC}"
        echo ""
        echo "Next steps:"
        echo "  1. Build all implementations: scripts/tools/build/test-all-builds.sh"
        echo "  2. Run performance tests: scripts/tools/testing/run-all-tests.sh --events 1000 --duration 10s"
        echo "  3. Quick test: scripts/tools/testing/run-all-tests.sh --events 100 --duration 5s"
        echo ""
        if [[ $WARNINGS -gt 0 ]]; then
            echo -e "${YELLOW}Note:${NC} Some warnings were found. Review them above."
        fi
        return 0
    else
        echo -e "${RED}✗ Some checks failed.${NC}"
        echo ""
        echo "Remediation steps:"
        echo "  1. Install missing tools: scripts/infrastructure/setup/setup-environment.sh"
        local shell_type
        shell_type=$(detect_shell)
        if [[ "$shell_type" != "unknown" ]]; then
            echo "  2. Activate mise: eval \"\$(mise activate $shell_type)\""
        else
            echo "  2. Activate mise: eval \"\$(mise activate bash)\"  # or zsh"
        fi
        echo "  3. Install all tools: mise install"
        echo "  4. Re-run this script: scripts/infrastructure/setup/verify-environment.sh"
        echo ""
        return 1
    fi
}

# Main execution
main() {
    print_header "mise Environment Verification"
    echo "This script checks that all required tools are properly installed via mise."
    echo ""

    # Run all checks
    check_mise_installed
    check_mise_tools
    check_mise_runtime_management
    check_system_packages

    # Print summary
    print_summary
}

# Run main function
main
