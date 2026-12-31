# Pariksha

Test-series portal for students all over India, with a built-in CRM. There is one platform and the database has no institutes: `platform_profile` holds one row (name, address, tax details), and only `audit_logs` has row-level security. The C# services still pass the platform's id as `tenantId`; `RoutineCallBuilder` leaves it out of the call. Roles: SuperAdmin, Admin, Teacher, Counsellor, Accounts, Student, and two stages: Applicant (applied to teach) and Guest (a browser that is not signed in).

- `CRMApi`: ASP.NET Core on .NET 10, Dapper, PostgreSQL. Optional Redis. Hangfire jobs run inside the API.
- `CRMUI`: React 18, TypeScript, Vite, Tailwind.

Start Claude Code in this folder. The guardrails in `.claude/settings.json` do not load when a session starts in `CRMApi` or `CRMUI`.

## Commands

From `CRMApi`:

| Task | Command |
|---|---|
| Build | `dotnet build Pariksha.slnx` |
| Unit tests (no database needed) | `dotnet test Pariksha.slnx` |
| Run the API at http://localhost:5001 | `dotnet run --project src/Pariksha.Api` |
| Rebuild the generated SQL | `powershell -ExecutionPolicy Bypass -File database\build.ps1` or `bash database/build.sh` |
| SQL and row-level security tests (needs PostgreSQL and `psql`) | `bash tests/sql/run.sh`, options in `tests/sql/README.md` |

If `psql` is not on PATH, add PostgreSQL's `bin` folder for that one command, in Git Bash: `PATH="/c/Program Files/PostgreSQL/17/bin:$PATH" bash tests/sql/run.sh`. It needs the three role passwords, which the user sets. Never ask for them in chat. It drops and rebuilds `pariksha_test`.

From `CRMUI`:

| Task | Command |
|---|---|
| Run at http://localhost:5173 (the API accepts only this origin) | `npm run dev` |
| Type-check | `npm run typecheck` |
| Production build | `npm run build` |

`CRMUI` has no lint or test script. Do not claim that frontend tests passed.

## Architecture

- Dependencies point inward: Api -> Infrastructure -> Application -> Domain. Controllers only translate HTTP. Rules live in `Application` services, which return a `Result` for expected failures.
- Repositories call stored routines by name through `DbExecutor`. It opens a transaction and says whether it is a platform call, which the audit log's delete rule reads.
- Database source files are `CRMApi/database/tables/` and `CRMApi/database/routines/`. The API never creates or changes the database.
- In `CRMUI`, `src/types/` is the API contract. Each function in `src/api/` has a mock branch and a real branch: keep both working.

## Rules

- **Whose rows.** Nothing in the database separates rows by itself. A routine that serves a student or a limited teacher must filter by that person or their subjects. Use `DbScope.Platform` only for sign-in, token refresh, SuperAdmin work, seeding and background jobs, and say why when you add a use.
- **No SQL text in C#.** Add or change a routine instead.
- **Generated files.** Never edit `02_tables.sql`, `03_routines.sql` or `install_all.sql` in `CRMApi/database`. Edit the source and rebuild.
- **Database changes.** Follow the `database-change` skill. After a change to tables, routines, repositories, `DbScope` or tenant resolution, have `tenant-isolation-reviewer` check it.
- **Change these together.**
  - UI text: `CRMUI/src/i18n/locales/en.json` and `hi.json`, with the same keys.
  - Role permissions: `RolePermissions.cs` in `Pariksha.Domain` and `CRMUI/src/lib/permissions.ts`.
  - Exam patterns: `ExamPatterns.cs` in `Pariksha.Domain` and `CRMUI/src/config/exams.ts`.
  - An endpoint and its page in `CRMApi/docs/`, where the module has one (modules 3 to 9).
- **Unit tests use fakes for the database.** `dotnet test` proves nothing about SQL or row-level security. If `tests/sql/run.sh` was not run, say so.
- **Secrets** live in environment variables or `dotnet user-secrets`. Never read or print them, or put them in a file. Every `VITE_` value is public in the browser.
- **Student answer key.** Never send correct options or solutions to a student outside the test's results policy.
- **`PaperShuffle`.** Never change its algorithm: stored answers depend on it.
- **Deployment.** Never push, deploy or run SQL on a real database without explicit approval. The deploy guides are in `CRMApi/deploy/`.
