# Pariksha as one platform: report

Date: 30 December 2026. Everything below is in the working folder and **not committed**. The state before the work is the git commit `bd5ece1`.

## What the app does now

| You asked for | What was built |
|---|---|
| Git, so every change can be undone | The project is a git repository with one commit of the earlier state |
| SuperAdmin on top, Admin below | `InstituteAdmin` is now `Admin`. The SuperAdmin has new screens: **Overview**, **Delete and restore**, and the **Activity log** (Admins see the log too). Only the SuperAdmin adds, changes or removes Admins |
| One platform for all of India | No institute has to be named anywhere. Everyone can see every published series. A new Google account becomes a student |
| Teacher makes, Admin checks, either makes it live | **Send for checking**, **Approve** or **Ask for changes**, then **Make live** now or at a chosen time. A teacher works only on their own subjects. The database refuses a live test that was not approved |
| Counsellor and Accounts unchanged | Their screens and rights are as they were |
| Five previous-year papers without signing in | Counted for each browser. The sixth asks for sign-in. There is a new series type, "Previous-year papers", which is always free |
| Teachers apply themselves | **Teach with us** (`/teach`). While waiting, the account opens that one page and no tests or staff screens. An Admin or the SuperAdmin approves with subjects, or rejects with a reason, on **Staff and roles** |
| Highest qualification and degree | Asked on the apply page. PDF, JPG or PNG, 5 MB at most, checked by what is inside the file and not by its name |

**How the degree is kept:** in the database, in a table of its own that the app can add to and read but not change. Only an Admin or the SuperAdmin can download it, and each download is in the activity log. It is not scanned for viruses.

**Deleting** hides things and can be undone. Payments, receipts, attempts and the activity log cannot be deleted.

## Choices made on the way

- The `tenants` table keeps one row and `tenant_id` stays in the tables. Taking it out would have meant rewriting over 200 database routines for no visible gain.
- A teacher with no subjects can make no test and change no question until an Admin chooses them. Before, no subjects meant all subjects. **Check your existing teachers.**
- When a teacher changes a test that was sent or approved, it has to be checked again. An Admin's own change does not need that.
- A test stays open until someone ends it, unless a closing time is chosen.
- Someone the SuperAdmin deleted cannot sign in again as a new student.
- An applicant cannot take tests while waiting. The apply page says so.
- `CRMApi/database/hosted/04_first_institute.sql` was removed: the API now makes the one row itself.
- `CLAUDE.md` and the guides were updated to describe the new model.

## What was tested

| Check | Result |
|---|---|
| Unit tests | 2,051 passed |
| Database tests on a temporary PostgreSQL 17, with a new file for all of this | all passed |
| 149 end-to-end checks against the running API, on a new database and on one upgraded from the old version | all passed on both |
| Upgrade files: with one institute they work, with two the first one stops and changes nothing | confirmed |
| Frontend type-check and production build; English and Hindi have the same texts | passed |
| In a browser with the real API: the five-paper limit, applying, approving, rejecting, a test from teacher to live, delete and restore, the activity log | worked |
| Demo mode, Hindi and phone size | the main new screens opened and worked. On a phone the staff pages still scroll sideways a little |

An independent review of the code found nine important problems. Eight are fixed:

- changing an approved test through a shared passage
- a new teacher without subjects editing every question
- a removed person keeping their rights for up to 15 minutes
- an Admin approving a version they had not read
- an Admin undoing their own demotion
- teachers releasing results of other subjects
- deleted people signing up again
- unsafe upgrade instructions

The ninth is the first item under "Still to do before a launch". The fixes were tested, but the reviewer did not look at them again.

Also fixed on the way: "too many requests" no longer signs students out, two database tests that failed because their dates had passed, a wrong end time on the dashboard, and a sign-out button that was off the screen on phones.

**Not tested:** real Google sign-in (it needs your client id), your own database, and anything on a server. There are no automated frontend tests. Someone who reads Hindi well should check the new Hindi texts.

## Start it on your computer

Your own database has **not** been touched. It must be updated once before the new version starts.

**1. Stop** the API and `npm run dev` if they are running.

**2. Back up and update the database.** These commands are for PostgreSQL 17 installed on Windows with a database called `pariksha`. Open PowerShell in `C:\workspace\ExamsApp\CRMApi`. Each command asks for a password.

```powershell
& "C:\Program Files\PostgreSQL\17\bin\pg_dump.exe" -h localhost -U postgres -Fc -f "$HOME\pariksha-before.dump" pariksha
```

```powershell
& "C:\Program Files\PostgreSQL\17\bin\psql.exe" -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0017_single_platform.sql
```

```powershell
& "C:\Program Files\PostgreSQL\17\bin\psql.exe" -h localhost -U pariksha_migrator -d pariksha -1 -v ON_ERROR_STOP=1 -f database\tables\0018_teacher_applications.sql
```

```powershell
& "C:\Program Files\PostgreSQL\17\bin\psql.exe" -h localhost -U pariksha_migrator -d pariksha -q -v ON_ERROR_STOP=1 -f database\03_routines.sql
```

Run the 0017 and 0018 files once only. If one shows an error, stop there: nothing in that file was applied. For an empty new database, follow `CRMApi/database/README.md` instead.

**3. Start the API** in the same window and leave it open. `http://localhost:5001/swagger` should open.

```powershell
dotnet run --project src/Pariksha.Api
```

**4. Start the website** in a second window, in `C:\workspace\ExamsApp\CRMUI`. Then open `http://localhost:5173`.

```powershell
npm run dev
```

This needs the usual local settings: `Auth:EnableDevLogin` and `Seed:DemoData` on, and `Seed:SuperAdminEmail` with your Gmail. If you never set them, run `scripts\setup-dev.ps1` as described in `CRMApi/README.md`.

**5. Sign in** with **Log in**, then **Continue with Google**. On your computer this shows test accounts:

| To be | Choose |
|---|---|
| SuperAdmin | **Use another account**, then your `Seed:SuperAdminEmail` |
| Admin | `demo.admin@example.com` |
| Teacher | `demo.teacher@example.com` |
| Counsellor | `demo.counsellor@example.com` |
| Accounts | `demo.accounts@example.com` |
| Student | `demo.student1@example.com` |

**6. Try this:**

1. In a private window, take previous-year papers until the sixth asks you to sign in.
2. Sign in with a made-up email, open **Teach with us** and apply.
3. As SuperAdmin, approve it under **Staff and roles** and choose Physics.
4. As that teacher, make a test and send it for checking.
5. As Admin, approve it and make it live.

The example settings files in both folders may still mention the old institute setting, `VITE_TENANT_SLUG`. A safety rule in the project keeps me out of those files. The app ignores that setting, so you can delete the line. For real Google sign-in, the website needs a setting called `VITE_GOOGLE_CLIENT_ID`.

## Undo

Code: everything can be compared with, or returned to, commit `bd5ece1`. Database: restore the backup from step 2. The old code does not work with the updated database.

## Still to do before a launch

1. **Results while others still write.** If a test shows answers only after it closes and you end it early, students who have finished can see the answers while others are still working.
2. **Paying online.** The API can take payments, but the website has no checkout. The series page asks students to write to you.
3. **Real Google sign-in** with your client id, then a trial on the real address.
4. **Real content.** The seven previous-year papers are samples, not real papers.
5. **The five-paper limit** starts again when somebody clears their browser or uses a private window. Papers taken before signing in do not move to the new account.
6. **Exam rules.** Section timers are shown but not enforced, JEE Advanced has no partial marking, and the exam patterns need checking against this year's rules.
7. **Hindi questions.** Only the app's own texts are in Hindi.
8. **Messages.** Nobody is told by email or WhatsApp when an application or a test is answered. They see it in the app.
9. **Legal pages, and parental consent for students under 18.** Decide too how long degrees are kept.
10. **A library with a known high-severity problem:** `Microsoft.Bcl.Cryptography` 10.0.2 needs an update.
11. **Teachers can read questions and answers of every subject**, though they can change only their own. Decide if that is what you want.
12. **Webhooks.** If you had set up Razorpay or WhatsApp for the demo institute, the last part of the webhook address is now `pariksha`.
