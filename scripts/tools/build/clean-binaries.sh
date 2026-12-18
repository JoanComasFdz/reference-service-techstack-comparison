#!/bin/bash

# Script to remove all binaries and build artifacts from service reference implementations
# This script cleans compiled code, build directories, and other generated artifacts

set -e  # Exit on error

# Every path below is relative to the repository root: work from there whatever the caller's directory
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$ROOT_DIR"

# What a build or a run leaves in an implementation's directory, whatever the language:
# .NET bin/ obj/, Maven and Cargo target/, Bun node_modules/ and Prisma's generated/, Python __pycache__/,
# the Bun and Go binaries, and stray logs. None of these names is tracked in git.
ARTIFACTS=(bin obj target node_modules generated __pycache__ bunReferenceService goReferenceService build.log service.log)

# Function to get directory size in KB
get_size() {
    du -sk "$1" 2>/dev/null | awk '{print $1}'
}

# Function to format size in human-readable format
format_size() {
    local size_kb=$1
    if [ "$size_kb" -ge 1048576 ]; then
        awk "BEGIN {printf \"%.2f GB\", $size_kb/1048576}"
    elif [ "$size_kb" -ge 1024 ]; then
        awk "BEGIN {printf \"%.2f MB\", $size_kb/1024}"
    else
        echo "${size_kb} KB"
    fi
}

echo "🧹 Cleaning binaries and build artifacts from all service implementations..."
echo ""

total_saved=0
for service in implementations/*/; do
    service=${service%/}
    before=$(get_size "$service")

    for artifact in "${ARTIFACTS[@]}"; do
        if [ -e "$service/$artifact" ]; then
            echo "  ✓ Removing $service/$artifact"
            rm -rf "${service:?}/$artifact"
        fi
    done

    after=$(get_size "$service")
    saved=$((before - after))
    total_saved=$((total_saved + saved))
    printf "%-40s Before: %-12s After: %-12s Saved: %s\n" \
        "$service:" "$(format_size "$before")" "$(format_size "$after")" "$(format_size "$saved")"
done

echo ""
echo "🧼 Cleaning global artifacts..."
# Clean all Python caches across the project
find . -type d -name "__pycache__" -prune -exec rm -rf {} + 2>/dev/null || true
find . -type f -name "*.pyc" -delete 2>/dev/null || true
# Clean all log files across the project, except logs/: the scripts that call this one
# (uninstall-environment.sh) are writing their own log there
find . -path ./logs -prune -o -type f -name "*.log" -delete 2>/dev/null || true
echo "  ✓ Removed Python cache directories, compiled files and log files"

echo ""
printf "✅ Total space saved: %s\n" "$(format_size $total_saved)"
echo ""
echo "To rebuild, run the appropriate build command for each service:"
echo "  - Bun: bun install && bunx prisma generate && bun run build"
echo "  - .NET: dotnet build or dotnet publish"
echo "  - Go: go build -o goReferenceService"
echo "  - Java: mvn package"
echo "  - Python: No build needed (interpreted)"
echo "  - Rust: cargo build --release"
