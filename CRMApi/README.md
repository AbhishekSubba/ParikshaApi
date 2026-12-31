# Pariksha API

The .NET backend for Pariksha, the test-series portal and CRM for students all over India. There is one platform: every student sees every published series. The React app lives in `../CRMUI`.

**All nine modules are in this folder:** Module 1 (tenancy and sign-in), Module 2 (the question bank, with Excel and CSV import), Module 3 (tests, series, pricing and access), Module 4 (attempts), Module 5 (results, the student home, the admin dashboard and key corrections), Module 6 (the CRM: leads, follow-ups, batches, fees, online payments, receipts and GST), Module 7 (WhatsApp templates, campaigns, reminders and replies), Module 8 (the audit log, Excel reports, PDF receipts and the demo data) and Module 9 (one platform: visitors without sign-in, checking tests, teacher applications and the SuperAdmin's screens). The solution builds with no errors and its unit tests and database tests pass; the API has not yet been run against a live PostgreSQL by me, so see "First run" at the end.

## What you need

| Tool | Version | Why |
|---|---|---|
| .NET SDK | 10.0 | build and run |
| Docker Desktop | recent | PostgreSQL 17 and Redis |
| A Gmail address | yours | the platform SuperAdmin |
| Google OAuth client id | optional | real "Sign in with Google". Without it, use the development login. |

## Quick start (Windows, PowerShell, from this folder)

```powershell
# 1. Create .env with random secrets and store the same values in dotnet user-secrets
powershell -ExecutionPolicy Bypass -File scripts\setup-dev.ps1 -SuperAdminEmail you@gmail.com
#    add  -GoogleClientId <id>  when you have one

# 2. Start PostgreSQL and Redis. The first start builds the whole database from the files in the database folder.
docker compose up -d postgres redis

# 3. Build and test
dotnet build Pariksha.slnx
dotnet test Pariksha.slnx

# 4. Run the API
dotnet run --project src/Pariksha.Api
```

No Docker? Run `database/install_all.sql` by hand on your own PostgreSQL instead of step 2: `database/README.md` has the steps. **The API never creates or changes the database itself.**

Open `http://localhost:5001/swagger`, or open `src/Pariksha.Api/Pariksha.Api.http` in Visual Studio or in VS Code with the REST Client extension.

On the first start the API creates your SuperAdmin and creates the platform's own row and, with `Seed:DemoData` on, a few people. The development login signs in as any of them without Google:

| Email | Role |
|---|---|
| `demo.admin@example.com` | admin |
| `demo.teacher@example.com` | teacher (Physics) |
| `demo.counsellor@example.com` | counsellor |
| `demo.accounts@example.com` | accounts |
| `demo.student1@example.com` | student |

```http
POST http://localhost:5001/api/v1/auth/dev-login
Content-Type: application/json

{ "email": "demo.admin@example.com" }
```

With `Seed:DemoData` on (Development only), the platform also gets ten more students, three batches, fee plans with 12 payments and receipts, nine leads in every stage, two published test series, a scheduled test, seven free sample papers and the six WhatsApp templates, once. The list is in `docs/module-8-endpoints.md`.

The development login exists only when the environment is `Development` **and** `Auth:EnableDevLogin` is `true`. The route is not even mapped otherwise.

Everything in Docker instead: `docker compose up -d --build`. The API is then at `http://localhost:5001`.

## One platform

The `platform_profile` table holds exactly one row, `pariksha`. The API makes it on its first start, and `PlatformContextMiddleware` gives its id to every request. The database has no institutes: no table has a `tenant_id`.

| Role | What it does |
|---|---|
| SuperAdmin | the owner (`Seed:SuperAdminEmail`). Everything, and alone: adding, changing and removing Admins, deleting and restoring |
| Admin | everything else: checks tests, approves teachers, series and prices, students, the CRM |
| Teacher | questions and tests of the subjects an Admin chose |
| Counsellor, Accounts | leads and follow-ups; fees |
| Student | anyone who signs in with Google for the first time |
| Applicant | someone who applied to teach and waits for an answer. Opens nothing but the application |
| Guest | a browser that is not signed in. Five previous-year papers |

`AccountCheckMiddleware` compares the role in the access token with the database, so a person who was removed or whose role changed loses the old rights at once. The details are in `docs/module-9-endpoints.md`.

## Configuration

Secrets are never in code or in git. They come from environment variables (Docker) or `dotnet user-secrets` (your PC). `scripts/setup-dev.ps1` sets both for you. A double underscore in an environment variable is a colon in the setting name.

| Setting | Environment variable | Needed | Meaning |
|---|---|---|---|
| `Database:ConnectionString` | `Database__ConnectionString` | yes | the `pariksha_app` login. Used for every request. |
| `Jwt:SigningKey` | `Jwt__SigningKey` | yes | at least 32 random characters |
| `Jwt:AccessTokenMinutes` / `RefreshTokenDays` | | | 15 and 30 |
| `Google:ClientId` | `Google__ClientId` | for Google sign-in | the same client id the React app uses |
| `Cors:AllowedOrigins:0` | `Cors__AllowedOrigins__0` | | the React origin, `http://localhost:5173` by default. Nothing else may call the API from a browser. |
| `Seed:SuperAdminEmail` | `Seed__SuperAdminEmail` | first start | your Gmail. A SuperAdmin with it is created once. |
| `Seed:DemoData` | `Seed__DemoData` | | creates the demo people, five sample questions, and the demo data of Module 8 (students, batches, fees, leads, series, tests, sample papers). Ignored in Production. |
| `Seed:DemoAdminEmail` | `Seed__DemoAdminEmail` | | a **second** Gmail to be the demo admin. Default `demo.admin@example.com`. |
| `Auth:EnableDevLogin` | `Auth__EnableDevLogin` | | development login on or off. Only works in Development. |
| `Audit:RetentionDays` | `Audit__RetentionDays` | | how many days a row of the audit log is kept. Default 730; `0` keeps every row; otherwise at least 30 or the API refuses to start. The nightly clean-up needs Hangfire. |
| `Hangfire:Enabled` / `WorkerCount` | `Hangfire__Enabled` | | background jobs on or off (default on, 4 workers). Turn off for a copy of the API that only answers requests. |
| `Redis:Enabled` | `Redis__Enabled` | | `true` keeps the leaderboard cache in Redis and lets several API instances share live leaderboard updates. Default `false` (cache inside the process; fine for one instance). |
| `Redis:ConnectionString` | `Redis__ConnectionString` | when enabled | for example `localhost:6379`. Set it with user-secrets or an environment variable. |
| `Payments:Keys:1` | `Payments__Keys__1` | for online payments | **a secret.** 32 random bytes as base64 (`openssl rand -base64 32`). It encrypts the Razorpay keys each institute saves. Environment or user-secrets only. **Keep a copy**: with a lost key the saved Razorpay secrets cannot be read and each institute must enter them again. `scripts/setup-dev.ps1` makes one. |
| `Payments:CurrentKeyVersion` | `Payments__CurrentKeyVersion` | | which key encrypts new secrets. Default 1. To rotate, add `Payments__Keys__2`, set this to 2, and keep key 1 until every institute has saved its keys again. |
| `Payments:PublicApiUrl` | `Payments__PublicApiUrl` | for webhooks | the public address of this API, no slash at the end. It is the first part of the webhook address shown to the institute admin. |
| `WhatsApp:WebhookSecret` | `WhatsApp__WebhookSecret` | for delivery reports | **a secret.** `openssl rand -hex 32`. The WhatsApp provider signs each report with it (`X-Pariksha-Signature`). Empty refuses every report. Environment or user-secrets only. `scripts/setup-dev.ps1` makes one. |
| `WhatsApp:Provider` | `WhatsApp__Provider` | | only `fake` is built in: it writes messages to the log and sends nothing. A real provider is another `IWhatsAppProvider`. |
| `WhatsApp:BatchSize` / `MaxMessagesPerRun` / `Concurrency` | `WhatsApp__BatchSize` ... | | how the queue is sent: 50 messages taken at a time, at most 500 a minute, 4 at the same moment. |
| `WhatsApp:MaxAttempts` / `StaleMinutes` | `WhatsApp__MaxAttempts` ... | | a message is tried 5 times (after 1, 5, 15 and 60 minutes), and one left half sent by a stopped worker is put back after 10 minutes. |
| `WhatsApp:Fake:ApprovalSeconds` / `AutoDeliver` | `WhatsApp__Fake__ApprovalSeconds` ... | | how the log-only provider behaves: a template is approved after 45 seconds, and every message is reported delivered at once. |

## Folder map

```
CRMApi/
  Pariksha.slnx
  src/
    Pariksha.Domain/          roles, permissions, tenant rules, email and slug rules. No packages.
    Pariksha.Application/     services, DTOs, validators, Result and Error, repository interfaces
    Pariksha.Infrastructure/  DbExecutor (the one Dapper class), repositories that call routines by name, JWT, Google token check, seeding
    Pariksha.Api/             controllers, middleware, authentication, rate limits, Program.cs
  tests/
    Pariksha.Domain.Tests/
    Pariksha.Application.Tests/
    Pariksha.Infrastructure.Tests/   the payment-key encryption, the Razorpay client, the log-only WhatsApp provider, and the Excel and PDF writers (no network)
    sql/                      database tests for the stored routines (run.sh)
  database/                   all the SQL: roles, tables, functions and procedures, to run by hand (database/README.md)
  docker/postgres/init/       on a new volume: creates the two database logins and runs database/02 and 03
  docs/                       endpoint reference for each module, with example JSON
  scripts/setup-dev.ps1
```

Dependencies point inward: Api -> Infrastructure -> Application -> Domain. Controllers only translate HTTP. All rules live in `Application` services, which return a `Result` instead of throwing for expected failures.

## Database

PostgreSQL and **Dapper only**. There is no ORM, no EF migration and **no SQL text in the C# code**.

- **All SQL is in `database/`**, as files you run by hand: `install_all.sql` (logins, tables, functions and procedures), or its three parts `01_roles_and_schema.sql`, `02_tables.sql` and `03_routines.sql`. The source is one file per routine in `database/routines/` and one per group of tables in `database/tables/`; `database/build.sh` (or `build.ps1`) builds the three files from them. Steps and rules: `database/README.md`.
- **One Dapper class.** `DbExecutor` is the only place that talks to the database. A repository calls it with a routine name and its arguments, for example `_db.QueryAsync<Batch>(scope, "fn_batches_list", new { tenantId }, ct)`, and never opens a connection or writes SQL. `DbExecutor` reads the list of routines and their argument types from the database (`fn_db_routines()`), matches the C# names to the SQL names (`tenantId` is `p_tenant_id`), and runs `select * from fn_...(p_tenant_id => cast(@tenantId as uuid))` or `call sp_...(...)`. A wrong or missing argument is reported at once with the routine's name and arguments.
- Naming: `fn_<area>_<verb>` is a function that returns rows or a value, including a write that returns the saved row. `sp_<area>_<verb>` is a procedure with no result (a PostgreSQL procedure cannot return rows, so lists are always functions). Parameters are `p_*`. A name has one signature only.
- Every table has a GUID key, `created_at`, `updated_at` and `deleted_at` (soft delete). Money is `numeric(12,2)`. Times are UTC `timestamptz`.
- `DbExecutor` opens a transaction and calls `fn_app_set_context`, which sets `app.platform` for that transaction only. Only `audit_logs` has row-level security: rows can be deleted from it in the platform scope alone. The services still pass `tenantId` (the id of the platform row); `RoutineCallBuilder` drops it when the routine does not take it.
- Two database logins: `pariksha_migrator` owns the schema and runs the scripts. `pariksha_app` is what the API uses: it can select, insert and update, but cannot delete rows or change the schema.
- At start-up the API only checks that the scripts were run (`fn_db_ping`) and stops with a clear message if they were not.

## Question bank (Module 2)

Everything the React question bank, the question editor and the importer need. The endpoints are in the Module 2 endpoint reference.

**Subjects and topics.** Each institute has its own list for the five exam groups (JEE, NEET, UPSC, SSC, Banking). A new institute starts with a sensible list, and an admin can add, rename and remove subjects and topics (`/admin/taxonomy`). One that questions still use cannot be removed: `409 TAXONOMY_IN_USE`.

**Questions.** Single, multiple, numerical and passage. Rich text is HTML, and a formula is a `<span data-latex="...">`. Everything that comes in is cleaned (`IRichTextSanitizer`, an allow-list of tags) before it is stored, because students will see it. A question is published only when it passes the same checklist as the editor: `422 QUESTION_INCOMPLETE`, with `details.question` listing what is missing. A draft can be saved unfinished.

**Codes.** Every question gets a number for its institute and is shown as `Q-10482`. The `code` field is new: the React app should show it where it now shows the id.

**Marks.** The database stores marks lost as a positive number. The API sends and accepts the React shape: `marking.wrong` is zero or negative. Marks for a right answer are 0.25 to 20, with at most two decimals.

**The answer-key lock.** Once students have attempted a test that uses a question, changing its correct answer, its marks or its options would change their results. The database refuses it (`QUESTION_LOCKED`), and the service does the safe thing instead: it saves the change as a **new question**, archives the old one, and returns the new one with `replaces` set to the old id. Fixing the wording, the solution or the topic is still allowed in place. A question is locked as soon as any attempt exists on a test that contains it (Module 4).

**Teachers limited to some subjects.** An admin can limit a teacher to chosen subjects (`/crm/staff/{id}/subjects`). A limited teacher can add and change questions, and move them, only inside those subjects. A teacher with no list can change nothing yet. Anyone who is not a teacher is not limited.

**Import from Excel or CSV.** Two steps, as in the React app:

1. `POST /admin/imports` (multipart, `kind=questions` and the `file`) reads the first sheet, checks **every** row and saves **nothing**. The answer is the preview: row counts, the problems (row, column, what is wrong, how to fix it) and an `importId`.
2. `POST /admin/imports/{id}/confirm` saves the rows that passed, all together or not at all, as **drafts**, so a teacher reads each one before it goes live. A second click on Confirm finds nothing to take (`IMPORT_EXPIRED`).

The problems can be downloaded as a CSV or an Excel file (`GET /admin/imports/{id}/errors?format=csv|xlsx`), and the template too (`GET /admin/imports/template?kind=questions&format=csv|xlsx`). Limits: 10 MB, 5,000 rows, the first 2,000 problems stored (`errorsTruncated`, the counts stay exact), a preview waits 24 hours. A row that is already in the bank (same question text, ignoring case and spacing) or earlier in the sheet is skipped as a duplicate. In a sheet cell, a `$` always starts or ends a formula, as in `$\frac{1}{2}mv^2$`.

Students and leads use the same two steps (`kind=students` and `kind=leads`, Module 6). Each kind is one handler class (`IImportHandler`) with its own template and its own permission: the students import needs `manage-staff`, the leads import needs `edit-leads`.

**Security notes.**
- A formula in a downloaded problem report (text that starts with `=`, `+`, `-` or `@`) gets a leading apostrophe, so Excel does not run it.
- Uploads are limited to 10 MB and 60 columns by 20,000 rows when read, and are rate limited (10 a minute for each person). An .xlsx is a zip file, so these limits are also what protect the server from a zip bomb. Reading the sheet is done in memory.
- Only the person who uploaded a sheet can confirm it, cancel it or download its problems.

## Tests, series and access (Module 3)

The endpoints, with example JSON, are in `docs/module-3-endpoints.md`.

**Exam patterns.** The six patterns of the React app (JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL, Bank PO) live in code (`ExamPatterns`): sections, duration, marking and languages. A test's total marks and the marks of each question type come from its pattern, never from the request.

**Statuses.** The database keeps draft, scheduled, live, closed and archived. The API shows draft, scheduled, live and ended. A test's status is computed from its opening and closing times, so it is right even if the background job has not run yet.

**Open tests are frozen.** Once a test is live or finished, the database itself refuses to change it (`PK020`), and the API answers `409 TEST_LOCKED`.

**Who gets in.** A student may start a test that is open and (is free, or the student holds a valid subscription to its series, or is in a batch that was given the series). A test set to "batches" takes only those batches.

**Pricing.** Prices are in rupees with GST included. A coupon is a percentage (1 to 90) or an amount, may be limited to one series, may end on a day (India time) and may have a use limit. A coupon never makes a series cost less than ₹1. A student can pay for a series online (Module 6, below), and an admin can still give access by email (`/admin/series/{id}/grants`).

**Background jobs.** Hangfire runs in the API process on PostgreSQL (schema `hangfire`): the status sync every minute, subscription expiry every hour, the attempt sweep every minute (Module 4) and the results sweep every five minutes (Module 5). Module 7 adds four: the WhatsApp send queue and the starter of due campaigns (both every minute), the template review check (every minute) and the clean-up of half-sent messages (every five minutes). Module 8 adds one: a nightly clean-up of old audit rows (03:30 India time). Key corrections queue a rescore job. `Hangfire:Enabled=false` turns it all off; corrections are then scored inside the request, and WhatsApp campaigns are saved but nothing is sent.

## Attempts (Module 4)

The endpoints, with example JSON, are in `docs/module-4-endpoints.md`.

**One clock.** Every attempt routine takes the time as a parameter, from the API's one clock (`IClock`), so the database never has a second opinion about what "now" is, and the tests can move time.

**The deadline.** `now + duration`, or the close of the window for a test set to end there. A save or submit is accepted until the deadline plus the test's grace (10 seconds by default). A submit is never stamped later than the deadline.

**One running attempt.** Starting twice returns the same attempt (a lock for each student and test, and a unique index behind it). `max_attempts` is checked at start. A running attempt can always be resumed, whatever the window or the subscription says by then.

**The paper.** Questions shuffle inside their section and a passage stays together; options shuffle per question. The order comes from a seed stored on the attempt (`paper_seed`) and a fixed generator (`PaperShuffle`), so it is the same on every device and after a reload, and nothing about the order is stored. Answers are stored in the letters the student saw. Module 5 reads them back through `PaperShuffle.RealKey`. A test in `PaperShuffleTests` pins the order for a few seeds: never change the algorithm, because stored answers depend on it.

**The answer key never leaves the database for a student.** `fn_attempts_paper` does not read `is_correct`, the solution or the numeric answer, and `tests/sql/06_attempts.sql` checks its columns and its output.

**Submitting.** Safe to repeat. The first call submits; later calls return the same time and change nothing. After a submit the answers are frozen by the database too (`PK030`). The "submit" event that Module 5 listens for (`IAttemptSubmittedHandler`) is raised once, by the call that did the submitting.

**Background jobs.** A job per attempt, scheduled at deadline + grace, and a sweep every minute as the safety net.

## Results (Module 5)

The endpoints, with example JSON, are in `docs/module-5-endpoints.md`.

**Scoring** runs when an attempt is submitted (`ScoringHandler`, an `IAttemptSubmittedHandler`), again when a student opens a result that has no score, and in a sweep every five minutes (`results-sweep`) as the safety net. The rules live in one pure class, `Pariksha.Domain.Results.Scorer`, so scoring the same attempt twice gives the same marks and a corrected key is applied by scoring again. Answers are read back through `PaperShuffle.RealKey`, so shuffled options are marked on the option chosen, not the letter.

**Ranks** use each student's first submitted attempt only. Higher score, then less time, then earlier submit. Percentile is the NTA kind. Results are hidden or shown by the test's results policy (`immediate`, `after_window`, `manual`); a test that hides answers never sends the correct options or the solution.

**Correcting a key** (`POST /admin/questions/{id}/correct-key`, institute admins only) is the one way to change the answer of a question students have answered. The old and new answers and the reason are kept, and the affected attempts are scored again by a background job. Student reports about questions (`question_issues`) are listed for the teachers who own the subject.

**Leaderboard.** Cached for about 20 seconds under a per-test version number; scoring bumps the version, so a new score shows at once. Browsers connected to `/hubs/results` (SignalR, token in `?access_token=`) are told to read it again. Turn on `Redis:Enabled` when you run more than one API instance.

**Batches.** `my-batch` leaderboards, batch filters on analytics and the student's batch name read the batches of Module 6. A student who is not in a batch gets `409 NO_BATCH`.

## The CRM and online payments (Module 6)

Leads, follow-ups, batches, students, fee plans, receipts and the accountant's ledger. The endpoints, with example JSON, are in `docs/module-6-endpoints.md`.

- **Leads to students.** Moving a lead to `admitted` makes the student account (signing in with the lead's Gmail), puts them in a batch, gives them the batch's series and builds their **fee plan** from the quote, all in one database transaction. A phone number is stored as 10 digits, shown masked, and every full look is written down.
- **Each institute is paid straight into its own Razorpay account.** The platform never holds the money. An institute saves its key id, key secret and webhook secret on the payment settings screen; Razorpay is asked to accept them first, and the secrets are stored **encrypted** (AES-256-GCM) with `Payments__Keys__1`, never sent back to any screen and never logged.
- **A payment is applied once, whichever way the news arrives.** The checkout window's signature is checked by the server (`/me/checkout/verify`), and Razorpay's webhook says the same a moment later. Razorpay's event ids are remembered, so a repeated event does nothing, and a payment that arrives after the checkout was marked abandoned is still accepted.
- **GST.** An institute with a GSTIN issues tax invoices (the price includes GST; the tax is split into CGST and SGST in the institute's own state, IGST elsewhere). One without issues receipts. A refund issues a credit note. Numbers have no gaps: `R/2627/000001`, `INV/2627/000001`, `CN/2627/000001`. Receipts, payment allocations, lead events and the record of who looked at a phone number can only be added to: the application's database login cannot change or delete them.

**Turning on online payments for an institute**

1. Set `Payments__Keys__1` (and `Payments__PublicApiUrl`). Local development: `scripts/setup-dev.ps1` does it.
2. As the institute admin, `PUT /api/v1/crm/payment-settings` with the Razorpay key id, key secret and webhook secret, and `enabled: true`. Start with Razorpay's **test** keys (`rzp_test_...`).
3. In Razorpay's dashboard, under Webhooks, add the `webhookUrl` that `GET /api/v1/crm/payment-settings` returns, with the same webhook secret, and turn on `payment.captured`, `order.paid` and `payment.failed`.

Razorpay cannot reach `localhost`. While developing, either use a tunnel and put its address in `Payments__PublicApiUrl`, or skip the webhook: the student's browser still calls `/me/checkout/verify` after paying.

**Known limits**

- If Razorpay accepts a refund and the database then fails, the books are not updated and a retry gets Razorpay's "already refunded" answer. It is logged; fix the books by hand.
- A refund made in Razorpay's dashboard is not synced: the webhook ignores refund events. Refund from the CRM screen.
- A refund is for the whole payment.
- The leads list is not paged (the board shows every lead).

## WhatsApp messaging (Module 7)

Message templates, campaigns to a group of students, a message to one lead, the fee reminder button, delivery counts and "STOP". The endpoints, with example JSON, are in `docs/module-7-endpoints.md`.

- **No WhatsApp account is needed to try it.** The built-in provider writes each message to the API log with the phone number masked and reports it delivered. It logs the full text of each message, so it is for development and demos, not for production.
- **Templates are checked before they are saved.** Only six variables can be filled in (`[Student name]`, `[Batch name]`, `[Amount]`, `[Due date]`, `[Test name]`, `[Test time]`). A saved template goes to the provider for approval and only an `approved` one can be sent. Every institute starts with six ready-made templates, already approved, one of them the fee reminder.
- **A campaign writes one message per person, with the text filled in.** A person who lacks a detail the template needs is skipped and counted, never sent a message with `[Due date]` left in it. People who switched off WhatsApp reminders, and numbers that are not 10 digits, are left out.
- **The queue is in the database.** A job sends it every minute. Several API servers can run at once: each message goes to one of them (`for update skip locked`). A failed message is tried again after 1, 5, 15 and 60 minutes, then given up. Sending is **at-least-once**: after a crash at the wrong moment a person can rarely get a message twice.
- **STOP is honoured.** A reply that is exactly `STOP`, `UNSUBSCRIBE`, `CANCEL`, `END`, `QUIT` or `OPT OUT` switches WhatsApp off for that person and drops their queued messages.
- **The webhook is signed.** `POST /api/v1/webhooks/whatsapp/{slug}` needs no sign-in; the body must carry a valid `X-Pariksha-Signature` (HMAC-SHA256 of the exact body with `WhatsApp__WebhookSecret`), which is checked before the institute is looked up.

**Trying it**

1. `scripts/setup-dev.ps1` (or set `WhatsApp__WebhookSecret` yourself). Hangfire must be on (the default).
2. Sign in as the demo admin and open `GET /api/v1/crm/whatsapp`. The six templates appear.
3. Make a campaign (`POST /api/v1/crm/whatsapp/campaigns`) and watch the API log: one line per message, and the counts on the campaign grow within a minute.
4. Failure paths: a number ending in `0000` is refused for good, one ending in `9999` fails for now and is tried again, and a template with the word "guaranteed" is rejected.

**Known limits**

- Sending is at-least-once, as above. The same is true if a one-off send is accepted by WhatsApp and the database then fails; the message is not written down and a retry sends it again.
- The built-in provider never reports `read` or replies, so those counts stay empty until a real provider calls the webhook.
- The six starting templates are marked approved without a real WhatsApp approval. With a real provider, edit and save each one so it is submitted.
- With `Hangfire:Enabled=false` nothing writes out or sends campaigns. A fee reminder and a message to a lead still work.
- A cancelled campaign no longer appears in the list, and the list shows the latest 50.

## Audit log, reports, PDF receipts and demo data (Module 8)

The endpoints, with example JSON, are in `docs/module-8-endpoints.md`.

- **The audit log** records who changed what in an institute: every staff `POST`, `PUT`, `PATCH` and `DELETE` that succeeded, and the `GET`s that hand out personal data or the books (exports, phone reveals, downloads). One global result filter does it, so no service had to change. A row keeps the person (name as it was then), the action (`admin-staff.update`), the kind and id of the record, the route **as written in the code** (never the real address), the status code, the IP address and the browser. **Bodies, query strings and tokens are never stored.** Students' requests, failed requests, sign-in and the webhooks are not recorded.
- **Best effort, at most once.** A row is written after the request has finished; if writing fails, the request still succeeded and a warning is logged. If you need a guarantee for one kind of change, write the row in the same transaction as the change (a later step, not done here).
- **Append only.** An institute can add and read its rows and never change them (the table has no update grant), and the database refuses deletes outside the platform's own scope. Only the nightly job, which runs in that scope, deletes rows older than `Audit:RetentionDays`, at most 100,000 a night.
- **Who reads it.** `GET /api/v1/admin/audit` for an Admin and the SuperAdmin.
- **Excel reports** (`GET /api/v1/admin/reports/{type}`): students, leads, fee dues, the payments ledger and a GST summary. Each needs the permission of the screen it comes from. A report is built from the same data as the CSV export of that screen, so the two never disagree. Money and counts are real numbers; everything else is text, so a phone number or `007` is kept and nothing is ever a formula. At most 50,000 rows, built while the request waits (no job, no link).
- **PDF receipts** (`GET /api/v1/crm/receipts/{id}/pdf`, and `GET /api/v1/me/receipts/{id}/pdf` for a student's own): a one-page A4 receipt, tax invoice or credit note made with QuestPDF from the saved receipt. Amounts are written with "INR" because the built-in font has no rupee sign.
- **Demo data** is made once, by the function `fn_seed_demo_data`, when `Seed:DemoData` is on and the environment is not Production. It uses the same stored routines the application uses, so what it makes obeys every rule. The demo addresses (`demo.student3` to `demo.student12@example.com`) can belong to one institute only.

**Known limits**

- Reports and PDFs are made inside the request. There is no queue, no stored file and no report of test results yet; the CSV exports of the screens and the JSON receipts still exist.
- There is no demo data for finished attempts, so the results screens stay empty until someone takes a test.
- The audit log has no screen in the React app yet.

## Packages added in Module 8

| Package | Version | Used for |
|---|---|---|
| QuestPDF | 2026.9.2 | the PDF receipts |

**QuestPDF's Community licence is free only for a company or person with less than USD 1 million a year in gross revenue** (and for non-profits and open-source work). Above that you need a paid licence. The code selects the Community licence (`QuestPDF.Settings.License`) in `ReceiptPdfRenderer`; change it there if your situation differs, and read the terms at questpdf.com/license. On Linux the image needs `libfontconfig1`, which the `Dockerfile` installs (not tested here).

## Packages added in Module 7

None. Module 7 uses what the earlier modules brought (Dapper, Npgsql, FluentValidation, Hangfire).

## Packages added in Module 6

None. Module 6 uses what the earlier modules brought (Dapper, Npgsql, FluentValidation, ClosedXML, Hangfire).

## Packages added in Module 5

| Package | Version | Used for |
|---|---|---|
| StackExchange.Redis | 2.13.23 | the leaderboard cache |
| Microsoft.AspNetCore.SignalR.StackExchangeRedis | 10.0.15 | SignalR across several API instances |

## Packages added in Module 3

| Package | Version | Used for |
|---|---|---|
| Hangfire.AspNetCore | 1.8.25 | background jobs |
| Hangfire.PostgreSql | 1.21.1 | job storage in PostgreSQL |

## Packages added in Module 2

| Package | Version | Used for |
|---|---|---|
| ClosedXML | 0.105.1 | reading and writing .xlsx |
| HtmlSanitizer | 11.0.75 | cleaning rich text |

**These two version numbers came from a package index lookup that could not be checked end to end.** If `dotnet restore` says a version does not exist, change it in `Directory.Packages.props` to the latest one shown on nuget.org.

## Sign-in

1. The React app gets a Google ID token and sends it to `POST /api/v1/auth/google`.
2. The API verifies it with Google (audience = `Google:ClientId`, email verified). The email must already be on an institute's list, which an admin put there. An unknown email gets `404 ACCOUNT_NOT_FOUND`.
3. One Gmail is one account, and dots and `+tags` do not count (`a.b+x@gmail.com` is `ab@gmail.com`). The first sign-in binds the Google subject to the account. A different Google account on the same email later gets `403 GOOGLE_ACCOUNT_MISMATCH`.
4. The API returns an access token (15 minutes) and a refresh token (30 days, rotated on every use). The database keeps only a hash of the refresh token. Using an old refresh token again revokes the whole chain.

## Tests

```powershell
dotnet test Pariksha.slnx
```

The unit tests need no database and no network. The Razorpay client is tested against a stand-in HTTP handler, so no test calls Razorpay.

The stored routines, constraints and row-level security have their own tests in `tests/sql`. They build a throwaway `pariksha_test` database from the files in `database/` and run as the real application login. `RoutineCallBuilderTests` checks how a C# call becomes a routine call. From this folder, in Git Bash or WSL:

```bash
PSQL_CMD="docker compose exec -T postgres psql" bash tests/sql/run.sh
```

See `tests/sql/README.md`. An automated integration suite with Testcontainers is planned for a later module.

## Troubleshooting

| You see | Do this |
|---|---|
| `The database has no Pariksha functions and procedures yet` at start | The scripts were not run on this database. Run `database/install_all.sql` (see `database/README.md`). |
| `The database has no routine named fn_...` or `function ... does not exist` | The database is older than the API. Run `database/03_routines.sql` again (docker: see `database/README.md`). |
| `The Pariksha tables already exist` | `02_tables.sql` runs once. To start again while developing, run `99_reset_dev.sql` first. |
| `Jwt:SigningKey` error at start | Run `scripts/setup-dev.ps1`, or set `Jwt__SigningKey` to 32 or more characters. |
| `password authentication failed` | The database volume was created with other passwords. `docker compose down -v`, then up again. This erases local data. |
| `Seed:DemoAdminEmail is the same Gmail as Seed:SuperAdminEmail` | One Gmail is one account. Use a second Gmail, or leave the demo admin empty. |
| `ACCOUNT_NOT_FOUND` on Google sign-in | The email is not on any list. Invite it from the staff screen, or add it with the platform tenants API. |
| `INVALID_GOOGLE_TOKEN` | `Google:ClientId` does not match the client id the React app used to get the token. |
| `FILE_TOO_LARGE` on an import | The file is over 10 MB. Split it and upload the parts one at a time. |
| `IMPORT_COLUMNS_MISSING` | A column name is wrong or missing. Download the template from the importer and copy its first row. |
| `IMPORT_EXPIRED` on Confirm | The preview is more than a day old, was already confirmed, or belongs to someone else. Upload the file again. |
| `QUESTION_LOCKED` | Students have attempted a test that uses this question. Save it again from the editor: it is saved as a new question. |
| `ATTEMPT_ENDED` or `ATTEMPT_SUBMITTED` while a student is still typing | The clock ran out. The attempt was submitted with what was saved. Send the student to the result. |
| The question bank is empty in the demo institute | Sample questions are added once, when `Seed:DemoData` is on and the institute has none. Start the API again after turning it on. |
| `Payments:Keys:1 is not set` (500 when saving payment settings or taking a payment) | Set `Payments__Keys__1` to `openssl rand -base64 32` (or run `scripts/setup-dev.ps1`), then restart the API. |
| `RAZORPAY_KEYS_INVALID` | Razorpay did not accept the key id and secret. Copy them again from Razorpay's dashboard (API Keys). A test key needs a test-mode webhook. |
| `PAYMENTS_NOT_ENABLED` | The institute has not saved its Razorpay keys, or `enabled` is false. |
| Razorpay says the webhook failed | Check the webhook address, the slug at its end and that the webhook secret is the same one saved in payment settings. A wrong secret answers `401 WEBHOOK_SIGNATURE_INVALID`. |
| A campaign stays `scheduled` and nothing is sent | Hangfire is off (`Hangfire__Enabled=false`) or the API is not running. The jobs send the queue every minute. |
| `TEMPLATE_NOT_APPROVED` | The template is still `in-review` (45 seconds with the built-in provider) or was `rejected`; change it and save it again. |
| `NO_CONSENT`, `NO_PHONE`, `NOTHING_DUE`, `DETAILS_MISSING` | The person switched WhatsApp off, has no 10-digit number, owes nothing, or lacks a detail the template needs (the message names it). |
| The WhatsApp provider's reports get `401 WEBHOOK_SIGNATURE_INVALID` | `WhatsApp__WebhookSecret` is empty or differs from the one the provider signs with. The signature covers the exact bytes of the body. |
| `REPORT_TOO_LARGE` | The report has more than 50,000 rows. Choose fewer days or one batch. |
| A PDF receipt fails on Linux with a message about `libfontconfig` or `libSkiaSharp` | Install `libfontconfig1` on the machine (the `Dockerfile` does). |
| The API will not start and mentions `Audit:RetentionDays` | Use `0` (keep everything) or at least 30. |
| `LEAD_NEEDS_EMAIL` when admitting | Add the student's Gmail to the lead first. They sign in with it. |
| Browser says CORS | The React origin must equal `Cors:AllowedOrigins:0` exactly, including the port. |
| Port 5432 is taken | Another PostgreSQL is running. Stop it, or change the port in `docker-compose.yml` and in your connection strings. |

## First run

The solution compiles and all unit tests pass. The SQL (every routine, constraint and row-level-security rule) is tested against PostgreSQL 16 by `tests/sql/run.sh`, and every one of the 201 repository calls was checked against the real routines. What has **not** been run is the API itself against a database, so on the first start watch for:

1. the start-up message about missing scripts (run `database/install_all.sql`);
2. Hangfire.PostgreSql 1.21.1 with Npgsql 10 creating its tables in the `hangfire` schema;
3. QuestPDF 2026.9.2 and ClosedXML 0.105.1 writing a receipt and a report;
4. a request with a date, a list or a nullable value, because the type of every argument comes from the database, and a value Npgsql cannot convert shows up as a clear error naming the routine.

Paste any error to me and I will fix it.
