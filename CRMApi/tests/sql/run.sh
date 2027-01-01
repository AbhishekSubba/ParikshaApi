#!/usr/bin/env bash
# Database tests for the stored routines of Modules 1 to 8.
#
# It builds a THROWAWAY database (never your real one) from the SQL files in the database folder
# (02_tables.sql and 03_routines.sql, built from database/tables and database/routines), then runs the test files in this folder as the
# application role, so row-level security and the grants are tested the way the API meets them.
# A failed assert stops the run with a non-zero exit code.
#
# Against the docker database (Git Bash or WSL, from the CRMApi folder):
#   PSQL_CMD="docker compose exec -T postgres psql" bash tests/sql/run.sh
# Against a PostgreSQL on your machine:
#   PGHOST=127.0.0.1 PGPORT=5432 PG_ADMIN_PASSWORD=... PG_MIGRATOR_PASSWORD=... PG_APP_PASSWORD=... bash tests/sql/run.sh
#
# Settings (all optional):
#   PSQL_CMD             how to start psql, without the user and database. Default: psql -h $PGHOST -p $PGPORT
#   PG_TEST_DB           the throwaway database. It is dropped and rebuilt, so the name must end in _test.
#   PG_ADMIN_USER / PG_MIGRATOR_USER / PG_APP_USER and the matching *_PASSWORD
#   PASSES               how many times 03_routines.sql runs (default 2: it must be safe to run again)
set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DATABASE_DIR="${DATABASE_DIR:-$HERE/../../database}"

PGHOST="${PGHOST:-127.0.0.1}"
PGPORT="${PGPORT:-5432}"
PSQL_CMD="${PSQL_CMD:-psql -h $PGHOST -p $PGPORT}"
DB="${PG_TEST_DB:-pariksha_test}"
ADMIN_USER="${PG_ADMIN_USER:-postgres}"
MIGRATOR_USER="${PG_MIGRATOR_USER:-pariksha_migrator}"
APP_USER="${PG_APP_USER:-pariksha_app}"
ADMIN_PASSWORD="${PG_ADMIN_PASSWORD:-}"
MIGRATOR_PASSWORD="${PG_MIGRATOR_PASSWORD:-}"
APP_PASSWORD="${PG_APP_PASSWORD:-}"
PASSES="${PASSES:-2}"

die() { echo "error: $*" >&2; exit 1; }

[[ "$DB" == *_test ]] || die "PG_TEST_DB must end in _test, because this script drops it. Got: $DB"
[[ -d "$DATABASE_DIR/tables" && -d "$DATABASE_DIR/routines" ]] || die "SQL scripts not found in $DATABASE_DIR"

# run_file <user> <password> <database> <file>
run_file() {
  local user="$1" password="$2" database="$3" file="$4"
  PGPASSWORD="$password" $PSQL_CMD -U "$user" -d "$database" -v ON_ERROR_STOP=1 -q -f - < "$file"
}

# run_text <user> <password> <database> <sql>
run_text() {
  local user="$1" password="$2" database="$3" sql="$4"
  PGPASSWORD="$password" $PSQL_CMD -U "$user" -d "$database" -v ON_ERROR_STOP=1 -q -c "$sql"
}

echo "== Building $DB"
run_text "$ADMIN_USER" "$ADMIN_PASSWORD" postgres "drop database if exists $DB"
run_text "$ADMIN_USER" "$ADMIN_PASSWORD" postgres "create database $DB owner $MIGRATOR_USER"

# The same schema setup as database/01_roles_and_schema.sql (which also creates the two logins; the test cluster has them already).
run_text "$ADMIN_USER" "$ADMIN_PASSWORD" "$DB" "alter schema public owner to $MIGRATOR_USER; revoke all on schema public from public; grant usage on schema public to $APP_USER"

# The two files you run by hand are generated from the small source files, so build them first: the tests always run what the sources say.
bash "$DATABASE_DIR/build.sh" > /dev/null

echo "== 02_tables.sql"
run_file "$MIGRATOR_USER" "$MIGRATOR_PASSWORD" "$DB" "$DATABASE_DIR/02_tables.sql" > /dev/null

# 03_routines.sql is run again whenever a routine changes, so it must be safe to run again.
for pass in $(seq 1 "$PASSES"); do
  echo "== 03_routines.sql (run $pass of $PASSES)"
  run_file "$MIGRATOR_USER" "$MIGRATOR_PASSWORD" "$DB" "$DATABASE_DIR/03_routines.sql" > /dev/null
done

# The demo data needs a platform with nothing in it, so its test gets a copy of the database as it is now.
SEED_DB="${DB%_test}_seed_test"
run_text "$ADMIN_USER" "$ADMIN_PASSWORD" postgres "drop database if exists $SEED_DB"
run_text "$ADMIN_USER" "$ADMIN_PASSWORD" postgres "create database $SEED_DB template $DB owner $MIGRATOR_USER"

# The tests build on each other: the first one creates the platform and the people the others use.
for test in 01_content.sql 02_imports.sql 03_exam_change.sql 05_series_tests.sql 06_attempts.sql 07_results.sql 08_crm.sql 09_messaging.sql 10_audit.sql 12_routine_catalog.sql 13_single_platform.sql 14_past_paper_keys.sql 15_exam_plans.sql; do
  echo "== $test"
  run_file "$APP_USER" "$APP_PASSWORD" "$DB" "$HERE/$test"
done

echo "== 11_seed_demo.sql"
run_file "$APP_USER" "$APP_PASSWORD" "$SEED_DB" "$HERE/11_seed_demo.sql"

# 06_attempts.sql tests the real lock, which an attempt causes (07_results.sql corrects a locked key). This one tests what the lock DOES to the
# answer key, so it forces the lock for one question that has no attempt, runs, and puts the real routine back.
echo "== 04_answer_key_lock.sql"
run_file "$MIGRATOR_USER" "$MIGRATOR_PASSWORD" "$DB" "$HERE/support/force_lock.sql" > /dev/null
run_file "$APP_USER" "$APP_PASSWORD" "$DB" "$HERE/04_answer_key_lock.sql"
run_file "$MIGRATOR_USER" "$MIGRATOR_PASSWORD" "$DB" "$DATABASE_DIR/routines/fn_question_is_locked.sql" > /dev/null

echo "== All database tests passed"
