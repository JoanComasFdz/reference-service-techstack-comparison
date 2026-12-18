#!/bin/bash
# Joins this devcontainer to a Docker network on the host, creating the network if needed, so the containers on it
# are reachable by name. Usage: connect-network.sh <network>
set -euo pipefail

network=${1:?usage: connect-network.sh <network>}
container=$(hostname)  # Docker sets the hostname to the container's short ID

docker network inspect "$network" >/dev/null 2>&1 || docker network create "$network"
if docker inspect -f '{{json .NetworkSettings.Networks}}' "$container" | jq -e --arg n "$network" 'has($n)' >/dev/null; then
    echo "Already on $network"
else
    docker network connect "$network" "$container"
    echo "Joined $network"
fi
