# Module 8: audit log, Excel reports, PDF receipts and demo data

Who did what in an institute, five Excel reports, receipts as PDF files, and a start-up step that fills the demo institute with believable data. All routes are under `/api/v1`, JSON is camelCase, and (as everywhere) staff routes need the `X-Tenant` slug header and a bearer token.

## Who can do what

| Role | Can |
|---|---|
| SuperAdmin | read the platform's own audit log (`GET /platform/audit`) |
| InstituteAdmin | read the institute's audit log; every report; any receipt as a PDF |
| Teacher | the `students` report |
| Counsellor | the `students` and `leads` reports |
| Accounts | the `students`, `fee-dues`, `payments` and `gst-summary` reports; any receipt as a PDF |
| Student | their own receipts as PDF files |

A report needs the same permission as the screen it comes from (`students` = `view-students`, `leads` = `view-leads`, the other three = `see-revenue`). `GET /admin/reports` lists only the reports the signed-in person may download, and asking for another one answers `403`.

## How the audit log works

- **What is written down.** Every staff request that changes something and succeeded: `POST`, `PUT`, `PATCH` and `DELETE` that answered `2xx`. A `GET` is written only when its action name starts with `Export`, `Reveal` or `Download` (the CSV exports, the phone-number reveal, receipt PDFs and reports), because those hand out personal data or the books.
- **What is not.** Students' own requests, requests that failed (`4xx`, `5xx`), sign-in and sign-out (the refresh tokens already record them), the health check, and anything with no signed-in person (the payment and WhatsApp webhooks).
- **What a row holds.** When, who (id, name as it was then, role), what (`admin-staff.create`: the controller and the action in kebab-case), the kind and id of the record when the route carries one, the method, the **route as written in the code** (`api/v1/admin/staff/{id}`, never the real address, so no search text or phone number lands in the log), the status code, the IP address and the browser. **Request and response bodies, query strings and tokens are never stored.**
- **Best effort, at most once.** The row is written after the request has already finished. If the write fails the request still succeeded and a warning goes to the API log, so a rare change may have no row. A row is never written twice for one request.
- **Append only.** An institute can add and read rows, never change or delete one (the database refuses it). Only the platform's cleanup job deletes rows.
- **Retention.** A daily job (needs Hangfire on) deletes rows older than `Audit:RetentionDays` (default 730, environment variable `AUDIT_RETENTION_DAYS`). `0` keeps every row, and otherwise the setting must be at least 30 or the API refuses to start. One run deletes at most 100,000 rows; the next day's run takes the rest.
- **The platform owner's own work** (creating and changing institutes) has no institute, so it sits in a separate list that only a SuperAdmin can read.

## Errors

The usual shape: `{ "code", "message", "details?", "traceId" }`.

| Status | Codes |
|---|---|
| 401 / 403 | not signed in or not allowed |
| 400 | `REPORT_TOO_LARGE` (more than 50,000 rows: choose fewer days or one batch) |
| 404 | `REPORT_NOT_FOUND` (no such report type), `RECEIPT_NOT_FOUND` (a receipt of another institute or another student looks the same as one that does not exist) |
| 422 | `VALIDATION_FAILED` with `details` by field: `from`, `to` (not between 2000 and 2100, or the last day before the first), `action` (over 120 characters), `entityType` (over 80), `status` (over 30), `search` (over 100) |
| 429 | `RATE_LIMITED` (reports and PDFs: 10 requests a minute for each person) |

## Audit log

| Method and route | Who | Answer |
|---|---|---|
| `GET /admin/audit` | InstituteAdmin | `200` a page of rows of this institute, newest first |
| `GET /platform/audit` | SuperAdmin | `200` a page of the platform's own rows |

Query string, all optional: `actorId`, `action` (the start of the name, any case: `admin-staff` finds `admin-staff.create` and `admin-staff.update`), `entityType`, `entityId`, `from` and `to` (days like `2026-12-01`, Indian time, `to` included), `page` (from 1) and `pageSize` (1 to 100, default 20).

`GET /admin/audit?action=admin-staff&from=2026-12-01&pageSize=2`

```json
{
  "items": [
    {
      "id": "0193d5e2-7c1a-7b6e-8d0f-5a2e4c9b1f10",
      "at": "2026-12-05T10:42:17.318+00:00",
      "actorId": "0193d5e1-2f44-7a10-9c33-1b7d6e8a4f02",
      "actorName": "Kota Owner",
      "actorRole": "InstituteAdmin",
      "action": "admin-staff.update",
      "entityType": "admin-staff",
      "entityId": "0193d5e1-9a30-7d52-b4c1-3e0f7a6d2c88",
      "method": "PUT",
      "path": "api/v1/admin/staff/{id}",
      "statusCode": 200,
      "ip": "203.0.113.7"
    },
    {
      "id": "0193d5e2-5b90-7f21-a3d4-8c6e1b0a9e47",
      "at": "2026-12-05T10:41:02.004+00:00",
      "actorId": "0193d5e1-2f44-7a10-9c33-1b7d6e8a4f02",
      "actorName": "Kota Owner",
      "actorRole": "InstituteAdmin",
      "action": "admin-staff.create",
      "entityType": "admin-staff",
      "method": "POST",
      "path": "api/v1/admin/staff",
      "statusCode": 201,
      "ip": "203.0.113.7"
    }
  ],
  "total": 2,
  "page": 1,
  "pageSize": 2
}
```

`actorId`, `entityType`, `entityId` and `ip` are left out when there is no value (a create has no id in its route). The actor's name is the one the person had when the row was written, so a later rename does not rewrite history.

## Excel reports

| Method and route | Who | Answer |
|---|---|---|
| `GET /admin/reports` | any staff role | `200` the reports this person may download |
| `GET /admin/reports/{type}` | the permission of that report | `200` an `.xlsx` file (`Content-Disposition` names it, for example `payments-2026-12-05.xlsx`) |

### `GET /admin/reports`

```json
[
  { "type": "students", "title": "Students", "description": "Every student with batch, series, tests taken and average percentile.", "filters": ["batchId", "status", "search"] },
  { "type": "fee-dues", "title": "Fee dues", "description": "Each student's total fee, what was paid, the balance and the next instalment.", "filters": ["batchId", "status", "search"] },
  { "type": "payments", "title": "Payments (ledger)", "description": "Every payment in a period with its receipt number and tax split.", "filters": ["from", "to", "status", "search"] },
  { "type": "gst-summary", "title": "GST summary", "description": "Taxable value and tax by month and document type, for filing GST.", "filters": ["from", "to"] }
]
```

That is what an Accounts user sees. The five types are `students`, `leads`, `fee-dues`, `payments` and `gst-summary`. A report uses only the filters it lists and ignores the rest; `batchId` is a batch id, `status` is the status of the screen the report comes from, `from` and `to` are days in Indian time and `search` is a name, e-mail or number to look for.

### `GET /admin/reports/payments?from=2026-12-01&to=2026-12-31`

The answer is the file itself: `Content-Type: application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`. One sheet. The first row is bold, frozen and has a filter, and every column is as wide as its longest value (up to a limit).

- **A report is its CSV export, as a workbook.** `students`, `fee-dues` and `payments` are read back from the same data as the CSV exports on their screens, so a report and its export can never disagree. `leads` hides phone numbers like the lead list does (a reveal is a separate, audited action). `gst-summary` has one row per month and document type.
- **Numbers are numbers.** Money, counts and percentiles are written as real numbers so the accountant can add them up. Everything else is text, so a phone number or `007` stays as it was, and a cell that starts with `=`, `+`, `-` or `@` is written as text and never becomes a formula.
- **At most 50,000 rows.** More than that answers `400 REPORT_TOO_LARGE`. The file is built while the request waits (no job, no download link), so keep to a month or a batch.

## Receipts as PDF

| Method and route | Who | Answer |
|---|---|---|
| `GET /crm/receipts/{id}/pdf` | `see-revenue` (InstituteAdmin, Accounts) | `200` a PDF of a receipt, tax invoice or credit note |
| `GET /me/receipts/{id}/pdf` | Student | `200` the same for the student's own receipt; another student's receipt is `404 RECEIPT_NOT_FOUND` |

`{id}` is the receipt id the JSON receipt routes of Module 6 return. The file is named after the receipt number with characters a file name cannot hold changed to `-` (`RCPT-2026-27-0001.pdf`).

- **One A4 page.** The institute's name, address and GSTIN, the document type and number, the date, the student, one line for what the payment was for, the tax split (taxable value, then CGST and SGST for the institute's own state or IGST for another) when the document carries tax, the total, and how it was paid (mode, method, reference). A credit note says "Amount given back" and names the receipt it reverses.
- **Amounts are written with "INR"**, not the rupee sign, because the built-in font does not carry it.
- **Made from the saved receipt, not from the payment**, so the PDF always shows what was issued, even after a refund.

## Demo data

Not an endpoint. When `Seed:DemoData` is on (`SEED_DEMO_DATA=true`, only with `API_ENVIRONMENT=Development`), the start-up fills the `demo-institute` once, after the sample questions are added:

- 10 more students (`demo.student3@example.com` to `demo.student12@example.com`, development login only) so there are 12 in all
- 3 batches (JEE Main 2028 - Morning, NEET 2027 - Evening, SSC CGL Foundation) with their students
- 2 published test series (JEE and NEET) and the coupon `WELCOME10`
- fee plans for every student and 12 payments with receipts, so the fee screens show paid, due and overdue
- 9 leads spread over every stage (new, contacted, demo booked, negotiation, lost) with follow-ups
- 1 scheduled JEE test built from the sample questions
- the 6 WhatsApp templates

It does nothing when the institute already has a batch, so a restart changes nothing. There is no data for finished attempts, so the results screens stay empty until someone takes a test.
