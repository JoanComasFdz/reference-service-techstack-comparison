#!/usr/bin/env bash
################################################################################
# Verify Environment Script
#
# Checks that every tool in .mise.toml is installed and runs, that the GraalVM
# JDKs 21 and 25 (with native-image), ICU (.NET; on Linux), clang (.NET Native AOT) and the Python
# service's packages are there, on macOS that the Xcode Command Line Tools are, and that Docker and its
# Compose v2 plugin work. Exits non-zero if a check fails.
#
# Usage: scripts/infrastructure/setup/verify-environment.sh
################################################################################

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../.." && pwd)"
source "${ROOT_DIR}/scripts/common.sh"

# mise resolves tool versions and the java@21 / java@25 aliases from .mise.toml in the
# current directory: run every check from the repository root, wherever the script is called from
cd "$ROOT_DIR"

# Report a missing tool rather than install it (.mise.toml turns auto-install on)
export MISE_EXEC_AUTO_INSTALL=false

PASSED=0
FAILED=0

pass() { echo -e "${GREEN}✓${NC} $1"; PASSED=$((PASSED + 1)); }
fail() { echo -e "${RED}✗${NC} $1"; FAILED=$((FAILED + 1)); }

# Usage: check <description> <command...>; passes when the command succeeds, showing the first line it printed
# (stdout; stderr only when stdout is empty, as for java -version, so mise's own warnings stay out)
STDERR_FILE=$(mktemp)
trap 'rm -f "$STDERR_FILE"' EXIT
check() {
    local description=$1 output
    shift
    if output=$("$@" 2>"$STDERR_FILE"); then
        [[ -n "$output" ]] || output=$(grep -v '^mise ' "$STDERR_FILE")
        pass "$description: $(head -n 1 <<<"$output")"
    else
        fail "$description ($*)"
    fi
}

echo -e "${BLUE}mise Environment Verification${NC}"
warn_java25_unavailable

# mise itself, and every tool .mise.toml asks for
if ! command_exists mise && [[ -x "$HOME/.local/bin/mise" ]]; then
    export PATH="$HOME/.local/bin:$PATH"
fi
if ! command_exists mise; then
    fail "mise is not installed (run scripts/infrastructure/setup/setup-environment.sh)"
    exit 1
fi
pass "mise $(mise --version)"
missing=$(mise ls --missing --no-header 2>/dev/null || true)
if [[ -z "$missing" ]]; then
    pass "Every tool in .mise.toml is installed"
else
    fail "Tools in .mise.toml that are not installed (run: mise install):"
    while IFS= read -r line; do echo "    $line"; done <<<"$missing"
fi

# One smoke check per tool, run through mise so the versions are .mise.toml's
# The GraalVM JDKs are not in [tools] (install-graalvm.sh installs them): without one, mise exec would run the system java
for java in 21 25; do
    if [[ "$java" == 25 ]] && java25_unavailable; then
        echo -e "${YELLOW}⚠${NC} GraalVM JDK 25: skipped, it has no build for Intel Macs (the Java 25 services are skipped)"
        continue
    fi
    if ! mise where "java@$java" &>/dev/null; then
        fail "GraalVM JDK $java is not installed (run: scripts/infrastructure/setup/install-graalvm.sh)"
        continue
    fi
    check "Java $java" mise exec "java@$java" -- java -version
    check "native-image (Java $java)" mise exec "java@$java" -- native-image --version
done
# Maven needs a JDK, and .mise.toml has no default java: run it with a GraalVM JDK, as the builds do
check "Maven" mise exec java@25 -- mvn --version
check "Go" mise exec -- go version
check "Rust" mise exec -- cargo --version
check "Bun" mise exec -- bun --version
check "k6" mise exec -- k6 version

# One .NET SDK per benchmarked version (implementations/dotnet<v>*); SDK 11 also builds performance-tester-dotnet
sdks=$(mise exec -- dotnet --list-sdks 2>/dev/null || true)
for major in 7 8 9 10 11; do
    sdk=$(awk '{print $1}' <<<"$sdks" | grep "^${major}\." | tail -1 || true)
    if [[ -n "$sdk" ]]; then pass ".NET SDK $major: $sdk"; else fail ".NET SDK $major is not installed"; fi
done
# dotnet build and run abort without ICU ("Couldn't find a valid ICU package")
# (setup-environment.sh installs it with the system prerequisites). macOS ships ICU (libicucore), and has no ldconfig.
if [[ "$(uname -s)" != "Darwin" ]]; then
    check "ICU (.NET globalization)" bash -c "/sbin/ldconfig -p | grep -m 1 'libicuuc\\.so'"
fi
# .NET Native AOT links with clang (setup-environment.sh installs it with the system prerequisites; on macOS it
# comes with the Xcode Command Line Tools, checked below)
check "clang (.NET Native AOT)" clang --version

# The native builds' compiler, linker and SDK on macOS
if [[ "$(uname -s)" == "Darwin" ]]; then
    check "Xcode Command Line Tools" xcode-select -p
fi

check "Python" mise exec -- python --version
check "Python service packages" mise exec -- python -c "import fastapi, uvicorn, psycopg, sqlalchemy, pika, setproctitle; print('fastapi, uvicorn, psycopg, sqlalchemy, pika, setproctitle')"

# Docker: the test scripts start the infrastructure with Docker Compose (the plugin, or the standalone docker-compose)
if check_docker; then
    PASSED=$((PASSED + 1))
else
    FAILED=$((FAILED + 1))
fi

echo ""
echo -e "${GREEN}Passed:${NC} $PASSED   ${RED}Failed:${NC} $FAILED"
if [[ $FAILED -gt 0 ]]; then
    echo "Install what is missing with scripts/infrastructure/setup/setup-environment.sh (or mise install), then run this again."
    exit 1
fi
echo "Next: scripts/tools/build/test-all-builds.sh, then scripts/tools/testing/run-all-tests.sh --events 100 --duration 5s"
