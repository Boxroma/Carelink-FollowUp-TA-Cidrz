#!/usr/bin/env bash
# Seed the local database (docker compose service "db").
# Usage: src/scripts/seed.sh [patients] [visits]      default: 10000 40000
# Full volume for the panel: src/scripts/seed.sh 100000 400000
set -euo pipefail

PATIENTS="${1:-10000}"
VISITS="${2:-40000}"

cd "$(dirname "$0")/../.."  # the repository root
docker compose -f src/docker-compose.yml exec -T db psql -U carelink -d carelink \
  -v patients="$PATIENTS" -v visits="$VISITS" -f - < src/api/seed/seed.sql
