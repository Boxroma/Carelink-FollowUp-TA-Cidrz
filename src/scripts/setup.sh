#!/usr/bin/env bash
# One-time setup from a clean clone: database, schema, seed data, web packages.
# Usage: src/scripts/setup.sh [patients] [visits]      default: 10000 40000
set -euo pipefail
cd "$(dirname "$0")/../.."  # the repository root

echo "==> Starting Postgres (docker compose)"
docker compose -f src/docker-compose.yml up -d --wait

echo "==> Creating the schema from the migrations"
dotnet tool restore
dotnet restore src/api   # dotnet ef builds without restoring, so fetch NuGet packages first
# Development settings hold the local connection string (appsettings.Development.json).
# On an empty database EF Core logs a harmless "Error" while looking for its
# migrations table; that log category is silenced here. A real failure still
# stops the script with an exception.
# (`env` because shell variable names can't contain the dots in the setting name.)
env ASPNETCORE_ENVIRONMENT=Development \
    "Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=None" \
    dotnet ef database update --project src/api/src/CareLink.FollowUp.Api

echo "==> Seeding data"
src/scripts/seed.sh "${1:-10000}" "${2:-40000}"

echo "==> Installing web packages"
npm ci --prefix src/web

echo "Done. Start the API and the screen as described in README.md."
