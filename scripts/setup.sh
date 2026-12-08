#!/usr/bin/env bash
# One-time setup from a clean clone: database, schema, seed data, web packages.
# Usage: scripts/setup.sh [patients] [visits]      default: 10000 40000
set -euo pipefail
cd "$(dirname "$0")/.."

echo "==> Starting Postgres (docker compose)"
docker compose up -d --wait

echo "==> Creating the schema from the migrations"
dotnet tool restore
dotnet restore api   # dotnet ef builds without restoring, so fetch NuGet packages first
# Development settings hold the local connection string (appsettings.Development.json).
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update --project api/src/CareLink.FollowUp.Api

echo "==> Seeding data"
scripts/seed.sh "${1:-10000}" "${2:-40000}"

echo "==> Installing web packages"
npm ci --prefix web

echo "Done. Start the API and the screen as described in README.md."
