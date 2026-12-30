# Database tests

These test the stored routines, the constraints and the row-level security of Modules 1 to 9 against a real PostgreSQL.
The C# unit tests (`dotnet test`) use fakes for the database, so this is the only place the SQL itself is checked.

`run.sh` builds a throwaway database called `pariksha_test` (it refuses any name that does not end in `_test`), applies
the files `database/02_tables.sql` and `database/03_routines.sql` (it builds them first with `database/build.sh`, and runs the routines twice because they must be safe to run again), and runs the test files
as the `pariksha_app` role. A failed `assert` stops the run with a non-zero exit code.

From the `CRMApi` folder, in Git Bash or WSL, against the docker database:

```bash
PSQL_CMD="docker compose exec -T postgres psql" bash tests/sql/run.sh
```

Against a PostgreSQL on your machine, give the three role passwords:

```bash
PGPORT=5432 PG_ADMIN_PASSWORD=... PG_MIGRATOR_PASSWORD=... PG_APP_PASSWORD=... bash tests/sql/run.sh
```

| File | What it checks |
|---|---|
| `01_content.sql` | seeding, taxonomy, questions (create, update, list, duplicate, archive, supersede), constraints, row-level security, grants, teacher subjects |
| `02_imports.sql` | import jobs: stored sheet, errors, claim once, commit, cancel, expiry, who can see what |
| `03_exam_change.sql` | moving a question to another exam group |
| `04_answer_key_lock.sql` | what the answer-key lock does to a question, with `support/force_lock.sql` forcing the lock on one question |
| `05_series_tests.sql` | Module 3: series, coupons, tests with sections and marking rules, status over time, the freeze once a test opens, access and subscriptions |
| `06_attempts.sql` | Module 4: marking and the paper (and that the answer key never leaves), the brief, start and resume, saving answers (seq, time, tab switches), submit (idempotent, the grace, the tab limit), the sweep, the real answer-key lock, privileges |
| `07_results.sql` | Module 5: saving a score (ranked first sitting only, replace on re-save), rank and NTA percentile, scopes, the leaderboard rows, who sees results when, the student's home (series, tests, running, days), bookmarks and question reports, the audited key correction, releasing results, the admin dashboard and analytics, the profile, privileges |
| `08_crm.sql` | Module 6: phone numbers (one lead per number, masked, every reveal written down), lead create and list, moving stages, the quote, admission (student, batch seat, series, fee plan, all or nothing), follow-ups, batches and seats, students, fee plans and allocation of payments to instalments, online payments (create, mark paid once, failed, abandoned, a late payment), the webhook event ledger, refunds and credit notes, receipt numbers without gaps, the GST split and summary, and that receipts, payment allocations, lead events and phone-reveal records are insert-only |
| `09_messaging.sql` | Module 7: phone and ₹ formatting (Indian grouping), filling a template once from left to right, the six default templates, template create/update/review by WhatsApp (an answer applies only to the submission it is about), the campaign groups and who agreed, the details a template can use, campaign create/launch/cancel/start (a message is queued only for people who agreed and have every detail the template needs), the send queue (claim without double-taking, retry, finish, a stopped worker), one-off messages to a lead and fee reminders, delivery reports that only move forward, replies and STOP (switches off the lead and the student), and that messages, templates and replies are never deleted and never cross institutes |
| `10_audit.sql` | Module 8: audit rows (the actor's name is looked up, the method is upper-cased, long text is cut), the list (newest first, filters by person, action prefix, kind of record, record and time, paging, a total), that one institute never sees or writes another's rows, that rows cannot be changed or deleted by an institute, the platform's own rows (no institute) and the cleanup of old rows |
| `11_seed_demo.sql` | Module 8: the demo data (ten students, three batches, twelve payments with a receipt each, nine leads in every stage, two published series with a coupon, a test from the sample questions, the six WhatsApp templates), that a second call changes nothing, that other institutes are untouched, and the refusals (no staff, a demo address already used by another institute, all undone) |
| `13_single_platform.sql` | Module 9: the platform row, checking tests (a teacher's change needs a new check, an approval counts for the version that was read, nothing goes live without approval), visitors (five papers, counted under a lock), deleting and restoring, teacher applications and their documents, who can make an Admin |
| `14_past_paper_keys.sql` | the keys of earlier papers: other accepted answers and dropped questions (saving, copying, importing, the lock, an audited correction), that the paper never carries them, "answer any N", saved questions, the year and paper of a test |
| `12_routine_catalog.sql` | the list of routines the API builds its calls from (`fn_db_routines`): every routine has one signature and named `p_snake_case` arguments that cannot collide, the kind and defaults of known routines, and `fn_app_set_context` (which sets the institute for a transaction) |


The tests build on each other and run in this order: 01, 02, 03, 05, 06, 07, 08, 09, 10, 11, 12, 13, 14, then 04 (which needs the data of the earlier ones).
