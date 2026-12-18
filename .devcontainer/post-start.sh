#!/bin/bash
# Runs on every container start (postStartCommand), as node in /workspace. Log: /tmp/poststart.log.
# A failed step is reported and the others still run.

exec > >(tee -a /tmp/poststart.log) 2>&1
cd /workspace || exit 1
source .devcontainer/lib.sh

step "Joining performance-infra (PostgreSQL, RabbitMQ)" bash .devcontainer/connect-network.sh performance-infra
step "Joining the Testcontainers network" bash .devcontainer/connect-network.sh performance-tester-testcontainers-network
step "Starting claude-devtools (http://localhost:3456)" bash .devcontainer/claude-devtools.sh start
finish
