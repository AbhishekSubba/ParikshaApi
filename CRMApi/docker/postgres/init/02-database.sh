#!/bin/bash
# Runs once, right after 01-roles.sh, the first time the postgres volume is created. Builds the tables, functions and
# procedures from the SQL files in the database folder (mounted at /database), as pariksha_migrator.
# To apply a changed routine to a database that already exists, see database/README.md.
set -euo pipefail

for file in 02_tables.sql 03_routines.sql; do
    echo "Running /database/$file"
    psql -v ON_ERROR_STOP=1 --quiet --username pariksha_migrator --dbname "$POSTGRES_DB" --file "/database/$file" > /dev/null
done
