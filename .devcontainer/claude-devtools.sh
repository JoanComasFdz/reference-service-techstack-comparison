#!/bin/bash
# claude-devtools (https://github.com/matt1398/claude-devtools), a web view of Claude Code's session logs, as a
# container next to this one on the host's Docker, reading the ~/.claude volume.
# Usage: claude-devtools.sh build   build the image (once; to rebuild: docker rmi claude-devtools:local)
#        claude-devtools.sh start   start it at http://localhost:3456
set -euo pipefail

VERSION=v0.5.0
IMAGE=claude-devtools:local
NAME=reference-service-techstack-comparison-claude-devtools
PORT=3456

build() {
    if docker image inspect "$IMAGE" >/dev/null 2>&1; then
        echo "$IMAGE already exists"
        return
    fi
    local dir
    dir=$(mktemp -d)
    git -c advice.detachedHead=false clone -q --depth 1 --branch "$VERSION" https://github.com/matt1398/claude-devtools.git "$dir"
    docker build -t "$IMAGE" "$dir"
    rm -rf "$dir"
}

start() {
    if ! docker image inspect "$IMAGE" >/dev/null 2>&1; then
        echo "$IMAGE not built: run bash .devcontainer/claude-devtools.sh build" >&2
        return 1
    fi
    if [[ "$(docker inspect -f '{{.State.Running}}' "$NAME" 2>/dev/null)" == "true" ]]; then
        echo "Already running"
        return
    fi
    docker rm -f "$NAME" >/dev/null 2>&1 || true
    # The volume mounted at ~/.claude in this container (devcontainer.json's mounts)
    local volume
    volume=$(docker inspect "$(hostname)" \
        -f '{{range .Mounts}}{{if eq .Destination "/home/node/.claude"}}{{.Name}}{{end}}{{end}}')
    [[ -n "$volume" ]] || { echo "No volume at /home/node/.claude" >&2; return 1; }
    docker run -d --name "$NAME" --restart unless-stopped \
        -v "$volume:/data/.claude:ro" -e CLAUDE_ROOT=/data/.claude -e PORT=$PORT -p "$PORT:$PORT" "$IMAGE" >/dev/null
}

case "${1:-}" in
    build) build ;;
    start) start ;;
    *) echo "usage: $0 build|start" >&2; exit 1 ;;
esac
