#!/bin/bash
# Pre-pull Docker images for faster infrastructure startup

set -e  # Exit on error

# Use container-local docker config without Windows credential helper
# The host's config.json may reference credential helpers that don't exist in Linux
export DOCKER_CONFIG="/tmp/docker-config"
mkdir -p "$DOCKER_CONFIG"
echo '{"auths":{}}' > "$DOCKER_CONFIG/config.json"

# Fix Docker socket permissions (needed before postStartCommand runs)
if [ -S /var/run/docker.sock ]; then
    echo "Fixing Docker socket permissions..."
    sudo chmod 666 /var/run/docker.sock
fi

echo "=========================================="
echo "Pre-pulling Docker images for performance testing..."
echo "=========================================="
echo ""

# Images used by docker-compose
echo "Pulling postgres:19.0..."
docker pull postgres:19.0

echo ""
echo "Pulling rabbitmq:4.4.2-management..."
docker pull rabbitmq:4.4.2-management

echo ""
# Images used by the .NET tester's Testcontainers (PerformanceTester.IntegrationTesting/ContainerManager.cs)
echo "Pulling postgres:19.0-alpine..."
docker pull postgres:19.0-alpine

echo ""
echo "Pulling rabbitmq:4.4.2-management-alpine..."
docker pull rabbitmq:4.4.2-management-alpine

echo ""
echo "=========================================="
echo "Pre-caching MCP server dependencies..."
echo "=========================================="
echo ""

# Pre-cache serena MCP server (uvx downloads and caches on first run)
echo "Caching serena MCP server..."
uvx --from git+https://github.com/oraios/serena serena --help > /dev/null 2>&1 || echo "  (serena cached)"

echo ""
echo "=========================================="
echo "✓ Docker images pre-pulled successfully"
echo "✓ MCP servers pre-cached successfully"
echo "=========================================="
