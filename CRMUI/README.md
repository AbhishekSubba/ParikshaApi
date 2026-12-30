# Pariksha

Test series portal for students all over India, with a built-in CRM (JEE, NEET, UPSC, SSC, Banking).
This is the **frontend** (`CRMUI`). The .NET 10 backend is in `../CRMApi`. By default all data comes from mock files in `src/mocks/`, behind a mock API layer in `src/api/` that is shaped like the REST API in `CRMApi`. See "Run against the real local API" below to use the real backend.

## Run it

You need Node.js 20 or newer. Run every command from this folder (`CRMUI`).

```bash
npm install        # run it again after pulling Module 6: it adds the editor and Excel packages
npm run dev        # opens http://localhost:5173
npm run typecheck  # strict TypeScript, no emit
npm run build      # typecheck, then a production build in dist/
```

## Sign in (demo)

> This section and the "Trying ... in the demo" sections further down describe the **mock data**: set `VITE_USE_MOCK_API=true` to use them. With the real API, sign in with the accounts in "Run against the real local API".

Sign-in is Google (Gmail) in the real build. The demo shows its own account chooser and contacts no Google service.
The email on file decides the role.

| Email | Role | Lands on |
| --- | --- | --- |
| aarav.sharma27@gmail.com | Student | /app |
| owner@pariksha-demo.in | Super admin | /platform |
| neha.verma@pariksha-demo.in | Admin | /admin |
| rajesh.kulkarni.phy@gmail.com | Teacher (Physics) | /admin |
| kavita.joshi.counsel@gmail.com | Counsellor | /crm/leads |
| sunil.rane.accounts@gmail.com | Accounts | /crm/fees |

Any other email becomes a new student. To try applying to teach, sign in with a new email and open `/teach`.

## Public pages

- `/teach`: apply to teach, with a degree as a PDF, JPG or PNG.
- `/series?kind=previous-year`: free papers. A visitor can take five of them without signing in.
- `/` landing, `/series` list (filter with `/series?exam=jee`, `neet`, `upsc`, `ssc`, `banking`), `/series/jee-main-2027` detail, `/pricing`.
- Mock dates are counted from today, so "Next test" always looks current.

## Try the empty, loading and error states

Every screen has all three. To see the error state, run this in the browser console and reload:

```js
localStorage.setItem('exams.mock.fail', '1');   // every mock API call now fails
localStorage.removeItem('exams.mock.fail');     // back to normal
```

Mock calls wait 250 to 600 ms, so loading skeletons are visible.

## How the code is laid out

```
src/
  api/          one file per area. Each function has a ".NET: METHOD /api/v1/..." comment
  app/          providers, router, route guards, nav config, layouts
  components/
    ui/         small building blocks (button, card, dialog, ...)
    common/     shared pieces (DataTable, StatCard, ConfirmDialog, EmptyState, ...)
  config/       env, constants, exam presets (JEE Main, NEET UG, UPSC, SSC CGL, Bank PO, ...)
  features/     one folder per area: public, student, attempt, admin, crm
  hooks/        small reusable hooks
  i18n/         English and Hindi strings
  lib/          formatters (INR, dates in IST), storage helpers
  mocks/        realistic Indian mock data
  schemas/      zod schemas used by forms
  types/        the data contract, one file per area
```

### Run against the real local API

`npm run dev` now calls the .NET API in `../CRMApi` by default. No file is needed: these are the defaults (`.env.example` lists them, copy it to `.env.local` only to change one):

| Variable | Default for `npm run dev` | Meaning |
| --- | --- | --- |
| `VITE_USE_MOCK_API` | `false` | `true` brings back the mock data from `src/mocks` (no API needed) |
| `VITE_API_BASE_URL` | `http://localhost:5001/api/v1` | the `http` profile of `Pariksha.Api` |
| `VITE_GOOGLE_CLIENT_ID` | empty | shows the real Google sign-in button. The same client id as `Google:ClientId` in the API |
| `VITE_DEV_LOGIN` | `true` | the sign-in dialog calls `POST /auth/dev-login` (email only, no Google). A production build defaults to `false` |

1. Start the API first: PostgreSQL running, `database/install_all.sql` run, then F5 on `Pariksha.Api` in Visual Studio (profile `http`). The API needs `Auth:EnableDevLogin=true` and `Seed:DemoData=true` in its user secrets (see `CRMApi/README.md`).
2. Check `http://localhost:5001/swagger` opens.
3. `npm run dev`, open `http://localhost:5173` (the API only accepts calls from exactly this address, so keep the port: Vite stops with an error if 5173 is taken).
4. **Log in** and choose one of the demo accounts (or type your `Seed:SuperAdminEmail` under **Use another account** to be the super admin): `demo.student1@example.com` (student), `demo.admin@example.com` (admin), `demo.teacher@example.com`, `demo.counsellor@example.com`, `demo.accounts@example.com`.

What the app does with the API: it sends the access token as `Authorization: Bearer`, renews it by itself with `POST /auth/refresh` when it expires (15 minutes by default) and repeats the failed call, tells the API on sign-out, and returns to the sign-in page when the session cannot be renewed. Errors keep the API's shape `{ code, message, details }`.

To go back to the mock data, create `.env.local` with the line `VITE_USE_MOCK_API=true` and restart `npm run dev`. If you switch between the two, sign out first: a mock session is not valid for the API.

Debugging tips: open the browser's **Network** tab and filter by `Fetch/XHR`. A `CORS error` means the page is not at `http://localhost:5173`. Without a Google client id, keep `VITE_DEV_LOGIN=true` for local testing.

Functions in `src/api/` each have a `!env.useMockApi` branch that calls `http.get/post/...`. The types in `src/types/` are the contract.

## Accessibility and design rules used throughout

- WCAG AA contrast in light and dark mode. Colour tokens live in `src/styles/globals.css`.
- Touch targets are at least 44 px. The question palette never relies on colour alone: each state also has its own shape and label.
- Every screen has a skip link, a visible focus ring, and works with the keyboard.
- Respects "reduce motion".

## Build progress

| Module | What | Status |
| --- | --- | --- |
| 1 | Foundation: tokens, UI kit, shared components, routing, layouts, Google login | Done |
| 2 | Public pages: landing, series list, series detail, pricing | Done |
| 3 | Student app: dashboard, my series, leaderboard, bookmarks, payments, profile | Done |
| 4 | Test instructions and attempt screen: timer, question palette, autosave, offline handling, tab-switch warnings, submit | Done |
| 5 | Result and analysis: score, rank, section comparison, time per question, strong and weak topics, question-by-question review with solutions, bookmarks, report an issue | Done |
| 6 | Admin: dashboard, question bank and editor, Excel import, test builder, series and pricing, students, batches, analytics | Done |
| 7 | CRM: leads kanban and table, lead detail, follow-ups, fees, WhatsApp, staff and roles | Done |

### Trying the exam in the demo

1. Sign in as `aarav.sharma27@gmail.com`. The home screen shows a half-finished Chemical Bonding test with about 24 minutes left. Tap **Continue**.
2. For a fresh start, open any test that has not opened yet from **My tests**. On its instructions page use **Demo only: open this test now**, tick the box and start.
3. To simulate no network, switch your browser to offline in the developer tools. Answers keep saving to the phone and are sent when the network returns.
4. To reset every attempt: run `localStorage.removeItem('exams.mock.attempts')` in the browser console and reload.

### Trying the result screens in the demo

1. Sign in as `aarav.sharma27@gmail.com`, open **My tests**, **Completed**, and choose **View result** on Full Test 07. The numbers match the design: 194 / 300, rank 1,284 of 18,452.
2. Submit a fresh test (see above) and you land on its result straight away. A test ended by the timer or by too many tab switches shows a notice at the top.
3. In **Question review**, open a question to see your answer, the right answer and the solution. **Save question** adds it to **Bookmarks**. Saved questions are kept in memory only in this demo, so a page reload brings back the original list.
4. **Review N questions** under a topic filters the list to that topic. **Download PDF** opens the browser's print dialog with every solution expanded: choose "Save as PDF". The real build can render the same page on the server.
5. **Report an issue** is checked by the same rules the .NET API will use (10 to 500 characters).

### Trying the admin screens in the demo

1. Sign in as `neha.verma@pariksha-demo.in` (admin) for every screen, or `rajesh.kulkarni.phy@gmail.com` (teacher) for the dashboard, question bank, tests, batches and analytics. Series and students are for the admin only.
2. **Question bank**: filter, select rows and use **Add to test**, **Change topic**, **Duplicate** or **Archive**. **New question** opens the editor with a formula button, a student preview and a publish checklist.
3. **Import from Excel**: upload an `.xlsx` or `.csv` that follows the template, or use **Try a sample file** to see an error report with 8 failed rows. Valid rows are added as drafts. The template and the error report download as `.csv`, which Excel opens.
4. **Tests**: create a test, add questions from the bank, choose one timer for the whole test or one per section, then **Send for checking**. An admin approves it, and then a teacher or an admin makes it live. The page tells you exactly what is missing. A live or ended test cannot be edited.
5. **Test series and pricing**, **Students** (add one, or import from Excel; students sign in with the Gmail address you enter) and **Batches** (add students by Gmail address) all work against the mock data.
6. **Results and analytics** shows tests that have ended. **Export summary** saves the numbers on screen as a `.csv`.
7. Everything you change is kept in this browser only. To reset the admin demo data, run `localStorage.removeItem('exams.mock.adminData'); localStorage.removeItem('exams.mock.questionBank')` in the console, then reload.

### Trying the CRM in the demo

1. Sign in as `kavita.joshi.counsel@gmail.com` (counsellor) for leads, follow-ups and WhatsApp. Use `sunil.rane.accounts@gmail.com` (accounts) for fees only, and `neha.verma@pariksha-demo.in` (admin) for everything, including **Staff and roles**.
2. **Leads**: switch between **Board** and **Table**. Drag a card to another column, or use the move menu on the card, which works with the keyboard and on a phone. Moving a lead to **Lost** asks for a reason first. **Add lead** checks the mobile number (10 digits, starting 6 to 9) and keeps WhatsApp consent off until you tick it.
3. **Lead detail**: the mobile number stays hidden until you choose **Show number**. Log a note, a call, a WhatsApp message or a follow-up from one box. **Edit quote** changes the scholarship (up to 30%) and the number of instalments, and the schedule below updates as you type.
4. **Follow-ups**: your own follow-ups for the week, with late ones listed first. Admins can switch to another counsellor or to everyone. **Mark done** closes one, and **Call now** opens the lead with the call form ready.
5. **Fees**: filter by batch or status, open a student to see every instalment, then **Record payment**. Cheques and bank transfers need a reference number. **Export CSV** saves the list on screen. **Remind all overdue** opens WhatsApp with the overdue group already chosen (`/crm/whatsapp?campaign=overdue`).
6. **WhatsApp**: write a template and send it for approval. A real approval takes a day or two, so the demo approves it after about 45 seconds and the page checks every 10 seconds. A message is only sent to families who agreed to WhatsApp, and the confirmation says how many will be skipped.
7. **Staff and roles**: answer applications to teach, choose a teacher's subjects, invite someone by Gmail address, change a role, or remove access. Only the super admin changes admins. You cannot change your own role. The table underneath shows what each role may do, and the menus and routes follow the same table (`src/lib/permissions.ts`).
8. Everything you change is kept in this browser only. To reset the CRM demo data, run `localStorage.removeItem('exams.mock.crmData')` in the browser console and reload.
