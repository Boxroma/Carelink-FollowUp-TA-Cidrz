#!/usr/bin/env bash
# Runs every automated test: the API tests (each run starts its own throwaway
# Postgres in Docker) and the screen tests. Needs Docker running and
# scripts/setup.sh (or `npm ci --prefix web`) done once.
set -euo pipefail
cd "$(dirname "$0")/.."

echo "==> API tests"
dotnet test api

echo "==> Screen tests"
npm test --prefix web
