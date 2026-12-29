#!/bin/bash
# Runs once, the first time the postgres volume is created. Creates the two database roles
# (the same as database/01_roles_and_schema.sql, which you run by hand on a PostgreSQL of your own):
#   pariksha_migrator  owns the schema and runs the SQL files of the database folder (02-database.sh runs them).
#   pariksha_app       what the API and Hangfire use. It cannot change the schema or run DELETE on
#                      business tables, and it is subject to row-level security.
set -euo pipefail

: "${PARIKSHA_MIGRATOR_PASSWORD:?Set PARIKSHA_MIGRATOR_PASSWORD in .env}"
: "${PARIKSHA_APP_PASSWORD:?Set PARIKSHA_APP_PASSWORD in .env}"

psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
    -v migrator_password="$PARIKSHA_MIGRATOR_PASSWORD" \
    -v app_password="$PARIKSHA_APP_PASSWORD" \
    -v db="$POSTGRES_DB" <<'EOSQL'
create role pariksha_migrator login password :'migrator_password';
create role pariksha_app login password :'app_password';

alter database :"db" owner to pariksha_migrator;
alter schema public owner to pariksha_migrator;
revoke all on schema public from public;
grant usage on schema public to pariksha_app;

-- Hangfire (Module 4) keeps its own tables here and manages them itself.
create schema if not exists hangfire authorization pariksha_app;
EOSQL
