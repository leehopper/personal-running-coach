#!/usr/bin/env bash
# Delete orphan e2e-*@runcoach.test accounts from the dev Postgres.
#
# The Playwright happy-path test registers a fresh
# `e2e-<uuid>@runcoach.test` on every run so re-runs never collide.
# Those rows accumulate in the dev DB over time. This script flushes
# them. Safe to run whenever. It only touches rows whose normalized
# email starts with `E2E-`.
#
# Use the local Compose database by default. Set the PostgreSQL client environment variables
# to target another development database.

set -euo pipefail

: "${PGHOST:=localhost}"
: "${PGPORT:=5432}"
: "${PGUSER:=runcoach}"
: "${PGPASSWORD:=runcoach_dev}"
: "${PGDATABASE:=runcoach}"

export PGHOST PGPORT PGUSER PGPASSWORD PGDATABASE

exec psql --quiet --no-psqlrc --set ON_ERROR_STOP=1 <<'SQL'
DELETE FROM "AspNetUsers"
 WHERE "NormalizedEmail" LIKE 'E2E-%@RUNCOACH.TEST';
SQL
