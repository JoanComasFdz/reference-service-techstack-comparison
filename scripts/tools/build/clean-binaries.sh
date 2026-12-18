#!/bin/bash

# Script to remove all binaries and build artifacts from service reference implementations
# This script cleans compiled code, build directories, and other generated artifacts

set -e  # Exit on error

# Every path below is relative to the repository root: work from there whatever the caller's directory
ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$ROOT_DIR"

# Function to get directory size in KB
get_size() {
    local dir=$1
    if [ -d "$dir" ]; then
        du -sk "$dir" 2>/dev/null | awk '{print $1}'
    else
        echo "0"
    fi
}

# Function to format size in human-readable format
format_size() {
    local size_kb=$1
    if [ "$size_kb" -ge 1048576 ]; then
        echo "$(awk "BEGIN {printf \"%.2f GB\", $size_kb/1048576}")"
    elif [ "$size_kb" -ge 1024 ]; then
        echo "$(awk "BEGIN {printf \"%.2f MB\", $size_kb/1024}")"
    else
        echo "${size_kb} KB"
    fi
}

# Array to store service names and sizes
declare -a services=("implementations/bun" "implementations/dotnet9" "implementations/dotnet9.events" "implementations/dotnet9aot" "implementations/dotnet10" "implementations/dotnet10.events" "implementations/dotnet10aot" "implementations/dotnet11" "implementations/dotnet11.events" "implementations/dotnet11aot" "implementations/dotnet8" "implementations/dotnet8.events" "implementations/dotnet8aot" "implementations/dotnet7" "implementations/dotnet7.events" "implementations/go" "implementations/java21.events" "implementations/java21quarkusgraal" "implementations/java21springboot" "implementations/java21springbootgraal" "implementations/java25.events" "implementations/java25quarkusgraal" "implementations/java25springboot" "implementations/java25springbootgraal" "implementations/python" "implementations/rust")
declare -A before_sizes
declare -A after_sizes

echo "🧹 Cleaning binaries and build artifacts from all service implementations..."
echo ""
echo "📊 Taking initial size snapshots..."
echo ""

# Take before snapshots
for service in "${services[@]}"; do
    before_sizes[$service]=$(get_size "$service")
    printf "%-25s %s\n" "$service:" "$(format_size ${before_sizes[$service]})"
done

echo ""
echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo ""

# Function to safely remove a file or directory
safe_remove() {
    local path=$1
    local description=$2
    if [ -e "$path" ]; then
        echo "  ✓ Removing $description"
        rm -rf "$path"
    fi
}

# Bun service
echo "📦 Cleaning Bun service..."
cd implementations/bun
safe_remove "bunReferenceService" "Bun binary"
safe_remove "node_modules" "node_modules directory"
safe_remove "generated" "Prisma generated code directory"
cd ../..
echo ""

# .NET services: dotnet<v>, dotnet<v>.events and dotnet<v>aot for each version
for v in 7 8 9 10 11; do
    for dir in "dotnet$v" "dotnet$v.events" "dotnet${v}aot"; do
        [ -d "implementations/$dir" ] || continue  # .NET 7 has no dotnet7aot
        echo "🔷 Cleaning $dir..."
        cd "implementations/$dir"
        safe_remove "bin" "bin directory"
        safe_remove "obj" "obj directory"
        safe_remove "build.log" "build log file"
        cd ../..
        echo ""
    done
done

# Go service
echo "🐹 Cleaning Go service..."
cd implementations/go
safe_remove "goReferenceService" "goReferenceService binary"
cd ../..
echo ""

# Java21.events service
echo "☕ Cleaning Java 21 Events service..."
cd implementations/java21.events
safe_remove "target" "target directory"
cd ../..
echo ""

# Java21quarkusgraal service
echo "☕ Cleaning Java 21 Quarkus GraalVM service..."
cd implementations/java21quarkusgraal
safe_remove "target" "target directory"
cd ../..
echo ""

# Java21springboot service
echo "☕ Cleaning Java 21 Spring Boot service..."
cd implementations/java21springboot
safe_remove "target" "target directory"
safe_remove "service.log" "service log file"
cd ../..
echo ""

# Java21springbootgraal service
echo "☕ Cleaning Java 21 Spring Boot GraalVM service..."
cd implementations/java21springbootgraal
safe_remove "target" "target directory"
cd ../..
echo ""

# Java25.events service
echo "☕ Cleaning Java 25 Events service..."
cd implementations/java25.events
safe_remove "target" "target directory"
cd ../..
echo ""

# Java25springboot service
echo "☕ Cleaning Java 25 Spring Boot service..."
cd implementations/java25springboot
safe_remove "target" "target directory"
safe_remove "service.log" "service log file"
cd ../..
echo ""

# Java25springbootgraal service
echo "☕ Cleaning Java 25 Spring Boot GraalVM service..."
cd implementations/java25springbootgraal
safe_remove "target" "target directory"
cd ../..
echo ""

# Java25quarkusgraal service
echo "☕ Cleaning Java 25 Quarkus GraalVM service..."
cd implementations/java25quarkusgraal
safe_remove "target" "target directory"
cd ../..
echo ""


# Python service
echo "🐍 Cleaning Python service..."
cd implementations/python
safe_remove "__pycache__" "__pycache__ directory"
find . -type f -name "*.pyc" -delete 2>/dev/null || true
find . -type d -name "__pycache__" -delete 2>/dev/null || true
cd ../..
echo ""

# Rust service
echo "🦀 Cleaning Rust service..."
cd implementations/rust
safe_remove "target" "target directory"
cd ../..
echo ""

# Global cleanup
echo "🧼 Cleaning global artifacts..."
# Clean all __pycache__ directories across the project
find . -type d -name "__pycache__" -exec rm -rf {} + 2>/dev/null || true
# Clean all .pyc files across the project
find . -type f -name "*.pyc" -delete 2>/dev/null || true
# Clean all log files across the project, except logs/: the scripts that call this one
# (uninstall-environment.sh) are writing their own log there
find . -path ./logs -prune -o -type f -name "*.log" -delete 2>/dev/null || true
echo "  ✓ Removed Python cache directories and compiled files"
echo "  ✓ Removed log files"
echo ""

echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo ""
echo "📊 Taking final size snapshots..."
echo ""

# Take after snapshots and calculate savings
total_saved=0
for service in "${services[@]}"; do
    after_sizes[$service]=$(get_size "$service")
    saved=$((${before_sizes[$service]} - ${after_sizes[$service]}))
    total_saved=$((total_saved + saved))

    printf "%-25s Before: %-12s After: %-12s Saved: %s\n" \
        "$service:" \
        "$(format_size ${before_sizes[$service]})" \
        "$(format_size ${after_sizes[$service]})" \
        "$(format_size $saved)"
done

echo ""
echo "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━"
echo ""
printf "✅ Total space saved: %s\n" "$(format_size $total_saved)"
echo ""
echo "To rebuild, run the appropriate build command for each service:"
echo "  - Bun: bun install && bunx prisma generate && bun run build"
echo "  - .NET: dotnet build or dotnet publish"
echo "  - Go: go build"
echo "  - Java: mvn package"
echo "  - Python: No build needed (interpreted)"
echo "  - Rust: cargo build --release"
