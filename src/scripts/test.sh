#!/usr/bin/env bash
# Runs every automated test: the API tests (each run starts its own throwaway
# Postgres in Docker) and the screen tests. Needs Docker running and
# src/scripts/setup.sh (or `npm ci --prefix src/web`) done once.
set -euo pipefail
cd "$(dirname "$0")/../.."  # the repository root

echo "==> API tests"
dotnet test src/api

echo "==> Screen tests"
npm test --prefix src/web
