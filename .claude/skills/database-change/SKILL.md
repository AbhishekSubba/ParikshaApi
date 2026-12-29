---
name: database-change
description: Adds or changes Pariksha PostgreSQL tables, columns, indexes, row-level security policies, grants and stored routines (fn_*, sp_*), including the matching C# repository call. Use when a task touches CRMApi/database, needs new data stored or queried, or reports a missing routine or a wrong routine argument.
---

# Changing the Pariksha database

Work from `CRMApi`. Background: `database/README.md` and `tests/sql/README.md`.

## Choose the path

- **Behaviour or query only:** change a routine (A).
- **New table, column, index, policy or grant:** add a table file (B), then the routines that use it (A).

## A. Routine

1. Use one file per routine: `database/routines/<name>.sql`. Read a similar routine first, for example `fn_batches_create.sql`.
2. Name it `fn_<area>_<verb>` if it returns rows or a value, or `sp_<area>_<verb>` if it returns nothing. Arguments are `p_snake_case`. A name has exactly one signature.
3. Start with a comment on what it does and returns. Then put this on a line of its own, exactly in this form, because the build rewrites it:

   ```sql
   select app_drop_routine('fn_area_verb');
   ```

4. Filter by `p_tenant_id` explicitly, and set `tenant_id` on every insert. Row-level security is the second barrier, not the only one.
5. Exclude soft-deleted rows (`deleted_at is null`) where the table has that column.
6. Do not use `security definer`. No routine does, and it would change whose rights apply.
7. Take care with `tenants`: it has no row-level security. A routine called for one institute must filter it by that institute's id.
8. Update the repository in `src/Pariksha.Infrastructure/Persistence/Repositories/`. C# `tenantId` becomes SQL `p_tenant_id`. Use `DbScope.ForTenant(tenantId)` unless the work really crosses institutes.

## B. Table

1. **Never change an existing file in `database/tables/`.** It may already have been run on a real database. Add a new file with the next number, holding only the change.
2. Start the file as `0013` to `0016` do: a comment, then `set app.platform = 'on';`.
3. Give a new table a GUID key, `created_at`, `updated_at`, `deleted_at` and `tenant_id`. Money is `numeric(12,2)`. Times are UTC `timestamptz`. Append-only tables may leave out `updated_at` and `deleted_at`: see `0016_audit_log.sql`.
4. Every tenant table needs all of this:

   ```sql
   alter table things enable row level security;
   alter table things force row level security;

   create policy things_tenant_isolation on things
       using (app_is_platform() or tenant_id = (select app_tenant_id()))
       with check (app_is_platform() or tenant_id = (select app_tenant_id()));

   grant select, insert, update on things to pariksha_app;
   ```

5. Grant the least that works: no `update` on append-only tables. Grant `delete` only when child rows are rewritten, and say why.

## Finish

1. Rebuild with `powershell -ExecutionPolicy Bypass -File database\build.ps1` or `bash database/build.sh`. Never edit `02_tables.sql`, `03_routines.sql` or `install_all.sql`.
2. Add checks to the matching file in `tests/sql/`. For tenant data, include one that a second institute cannot see or change the rows.
3. Run `dotnet build Pariksha.slnx` and `dotnet test Pariksha.slnx`. These use fakes for the database.
4. Run `tests/sql/run.sh` if PostgreSQL and `psql` are available. It drops and rebuilds only a database whose name ends in `_test`. If you cannot run it, report "SQL tests: not run".
5. Ask `tenant-isolation-reviewer` to review the changed files.

## Applying it to an existing database

Stop and ask for approval first. Tell the user which files to run:

- Changed routine: `database/03_routines.sql`, which is safe to run again.
- New table file: only that new file, never `02_tables.sql`. Run it as `pariksha_migrator`, before `03_routines.sql`.
