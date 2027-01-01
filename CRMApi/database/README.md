# The database scripts

Everything the database needs is in SQL files in this folder. **The API never creates or changes the database.** You run the files yourself, on a PostgreSQL 15 or newer (the project is tested on 16 and 17).

There is no SQL text in the C# code. Every repository calls a stored function or procedure by name, and one class (`DbExecutor`) is the only place that talks to the database.

## Install on a PostgreSQL of your own (pgAdmin, DBeaver or psql)

1. **Make the database.** Connected to the `postgres` database as `postgres`:
   ```sql
   create database pariksha;
   ```
2. **Open `install_all.sql`** in a query window **on the `pariksha` database**, signed in as `postgres` (or another superuser).
3. **Choose two passwords.** Near the top, replace the two `CHANGE_ME` with passwords of your own (letters and digits are the easiest to put in a connection string). The file refuses to run while `CHANGE_ME` is still there. Keep the passwords: the API needs the `pariksha_app` one. **Do not commit the edited file.**
4. **Run the whole file.** It takes a few seconds. It creates the two logins, the tables and every function and procedure.
5. **Give the API its connection string**, with an environment variable or `dotnet user-secrets` (never a file in git):
   ```powershell
   dotnet user-secrets set "Database:ConnectionString" "Host=localhost;Port=5432;Database=pariksha;Username=pariksha_app;Password=YOUR_APP_PASSWORD" --project src/Pariksha.Api
   ```
6. Start the API. If the scripts were not run, it stops at start-up and tells you so.

Prefer to run it in three steps? Run `01_roles_and_schema.sql` (edit its two passwords first), then `02_tables.sql`, then `03_routines.sql`. `install_all.sql` is exactly those three files one after the other.

## The files

| File | What it does | How often |
|---|---|---|
| `01_roles_and_schema.sql` | the logins `pariksha_migrator` (owns everything) and `pariksha_app` (what the API uses), the schema and its grants, the `hangfire` schema | once, as a superuser |
| `02_tables.sql` | all groups of tables, indexes, triggers, row-level-security policies and grants. Stops with a clear message if the tables already exist. | once, on an empty database |
| `03_routines.sql` | all 239 stored functions (`fn_*`) and procedures (`sp_*`). Each one is dropped and created again, no table or row is touched. | whenever a routine changes. Safe to run again. |
| `install_all.sql` | `01` + `02` + `03` in one file | once |
| `99_reset_dev.sql` | **development only.** Deletes everything so you can start again. It refuses to run until you edit one word in it. | when you want a clean database |
| `tables/*.sql` | the source of `02_tables.sql`: `0001_foundation.sql` ... `0025_plan_payments.sql` | |
| `routines/*.sql` | the source of `03_routines.sql`: one file per function or procedure | |
| `build.sh` / `build.ps1` | builds `02_tables.sql`, `03_routines.sql` and `install_all.sql` from `tables/` and `routines/` | after you edit a source file |

## Changing the database later

- **A routine** (a function or procedure): edit its file in `routines/`, run `build.ps1` (or `bash database/build.sh`), then run `03_routines.sql` on the database. The running API notices on its next call that a routine changed and reads the list again; restart it if a call fails with "function does not exist".
- **A table**: add a **new** file to `tables/` with the next number (`0026_...sql`) that holds only the change (`alter table ...`). Build, then run **only that new file** on your existing database. Never edit a table file that was already run: the database would then differ from the file. A new empty database gets everything from `02_tables.sql`.
- A routine whose arguments change: change the C# call in the repository to match. `DbExecutor` matches C# names to SQL names (`actorId` is `p_actor_id`, `from` is `p_from`; a `tenantId` the routine does not take is left out) and reports any difference with the routine's name and its arguments.

## Updating a database made before the single-platform change

Your data stays. Stop the API, back the database up, then run these files as `pariksha_migrator`, in this order. `-1` runs a file in one transaction and `ON_ERROR_STOP` ends it at the first problem, so a file that fails changes nothing. Use both:

```powershell
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0017_single_platform.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0018_teacher_applications.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0019_past_paper_keys.sql
psql -h localhost -U pariksha_migrator -d pariksha -v ON_ERROR_STOP=1 -f database\tables\0020_remove_institutes.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0021_question_pictures.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0022_pricing_plans.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0023_pricing_plans_add.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0024_exam_plans.sql
psql -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0025_plan_payments.sql
psql -h localhost -U pariksha_migrator -d pariksha -v ON_ERROR_STOP=1 -f database\03_routines.sql
```

`0020` removes the institute model. Stop the API and take a backup first, and check that the backup restores: the old API does not work after it, and the backup is the only way back. Run `0020` and `03_routines.sql` together, then start the new API. `0020` is one transaction of its own (so it needs no `-1`). It stops and changes nothing when `tenants` holds more than one row, or when the one row is suspended or deleted.

Run the table files once only. A database that already has `0017` and `0018` needs `0019` to `0025` and the last file; one that also has `0019` needs `0020` to `0025` and the last file. A database that already has `0021` needs only `0022` to `0025` and the last file, and one that already has `0024` needs only `0025` and the last file, before the new API starts. `0017` stops when the database holds more than one institute. It also renames `demo-institute` to `pariksha`: if you registered a Razorpay or WhatsApp webhook, change the last part of its address.

## Rules the scripts follow

- Names: `fn_<area>_<verb>` returns rows or a value; `sp_<area>_<verb>` is a procedure with no result. Arguments start with `p_`. A name has exactly one signature (no overloads), because the API finds a routine by its name. `tests/sql/12_routine_catalog.sql` checks this.
- Every table has a GUID key, `created_at`, `updated_at` and soft delete (`deleted_at`). There are no institutes, so no table has a `tenant_id`; only `audit_logs` has row-level security, for its delete rule. Money is `numeric(12,2)`. Times are `timestamptz`.
- `pariksha_app` can select, insert and update, but cannot delete rows of the business tables or change the schema.
- Why functions and not procedures for lists: a PostgreSQL procedure cannot return rows, so everything that returns rows is a function. Procedures are used for the nine writes that return nothing.

## Docker

`docker compose up -d postgres` builds the same database by itself, the first time the volume is created (`docker/postgres/init/01-roles.sh` makes the logins, `02-database.sh` runs `02_tables.sql` and `03_routines.sql`). To apply a changed routine to a volume that already exists:

```powershell
docker compose exec -T postgres psql -U pariksha_migrator -d pariksha -f /database/03_routines.sql
```

## Tests

`tests/sql/run.sh` builds a throwaway `pariksha_test` database from these files and checks the routines, constraints and row-level security. See `tests/sql/README.md`.
