# Technical plan: one platform for all of India

Status: approved scope, written before the edits. The state before the change is git commit `bd5ece1`.

## 1. One platform instead of many institutes

- The database keeps **one** row in `tenants`: the platform itself. The `tenant_id` columns and row-level security stay as internal
  plumbing. Taking them out would rewrite over 200 stored routines for no visible gain, and they still work as a safety net.
- The API works out the platform row by itself. The `X-Tenant` header, `VITE_TENANT_SLUG`, the "wrong institute" checks and the
  endpoints that create institutes go away.
- The first start creates the platform row, so a new installation needs no institute script.
- Upgrade script `0017`: refuses to run if a database holds more than one institute, because merging them is a decision for a person.

## 2. Roles

- `InstituteAdmin` becomes `Admin`. `SuperAdmin` belongs to the platform row, holds every permission and passes every Admin check.
- Only the SuperAdmin can add, change or remove an Admin. Admins manage Teachers, Counsellors and Accounts.
- Nobody can remove or demote the SuperAdmin from a screen.
- SuperAdmin screens: overview, manage everything (people, tests, series, questions, batches, leads, coupons: search, delete, restore), audit log.
- Delete is a soft delete with restore. Payments, receipts and the audit log cannot be deleted: they are the books.

## 3. Students and the catalog

- A Google account that is not on any list becomes a Student on first sign-in. Staff accounts still have to be added by hand.
- A series has a kind: `test-series` or `previous-year`. Previous-year papers are free for everyone.
- A test can stay open with no closing time, which self-study needs.

## 4. Test flow

| Step | Who | What happens |
|---|---|---|
| Add, edit | Teacher (own subjects only), Admin, SuperAdmin | the test is a draft |
| Send for checking | the same | `submitted` |
| Verify, or send back with a note | Admin, SuperAdmin | `approved` or `changes-requested` |
| Make live, now or at a time | Teacher (own subjects), Admin, SuperAdmin | allowed only when `approved` |

- A Teacher who changes an approved test sends it back to draft, so nothing unchecked goes live.
- Making a test live never accepts new content, only times.
- The rule is enforced in the service and again in the database.

## 5. Counsellor and Accounts

No change in what they can do.

## 6. Five papers without signing in

- The browser gets a guest key. The server counts, so the limit does not depend on the browser being honest about the number.
- A guest can only start previous-year papers. The sixth one answers `GUEST_LIMIT_REACHED` and the screen asks for sign-in.
- Guests do not count in ranks, student lists or enrolments.
- Limit of the approach: clearing the browser's data gives a new guest. "Per browser" cannot be stricter without asking who the person is.

## Order of work and checks

1. Database: new table file, routines, SQL tests.
2. API: roles, platform row, sign-up, test flow, guests, platform screens' endpoints, unit tests.
3. Frontend: types, API functions with their mocks, screens, English and Hindi text.
4. Run: unit tests, SQL tests on a throwaway PostgreSQL, type-check, build, then the real API and app in a browser.
5. Independent review of data separation and security, then the report.

## Added after the independent review

- An approval names the version the Admin read (`submittedAt`).
- The role in the access token is compared with the database on every staff request.
- A teacher without subjects can change no question. A deleted person who signs in again is refused, not signed up.

## Added while the work was running: teachers apply themselves

- Anyone who has signed in as a student can apply on `/teach`: highest qualification, subjects, experience, and the degree as a document.
- While the application waits, the account has the role `Applicant`. It opens the application page and nothing else: no tests, no staff screens.
- An Admin or the SuperAdmin approves (and picks the subjects) or rejects with a reason, on the staff page. Approved: `Teacher`. Rejected: `Student`
  again, and the person can apply once more.
- The document is stored in the database, in a table of its own, never in a folder a web server serves. PDF, JPG or PNG, 5 MB at most, checked by
  its first bytes and not by its name. Only an Admin or the SuperAdmin can open it, and every opening is in the audit log.
