# Module 6: the CRM (leads, follow-ups, batches, fees, online payments, receipts and the ledger)

Leads from the first enquiry to admission, follow-ups, batches and students, the fee plan of each student, online payments through the **institute's own Razorpay account**, receipts and GST tax invoices, refunds, the accountant's ledger and the Razorpay keys. All routes are under `/api/v1`, JSON is camelCase, money is in rupees (two decimals; Razorpay's paise appear only where named), dates are `yyyy-MM-dd`, times are ISO 8601 with an offset. A `DateTime` typed by staff ("2026-12-05T16:00") means **Indian time**.

## Who can do what

| Role | Can |
|---|---|
| Admin | everything in this module |
| Counsellor | view students and batches; view and edit leads and follow-ups; reveal a phone number |
| Accounts | view students and batches; see fees, the ledger, receipts and GST; write down fees; refund |
| Teacher | view students and batches |
| Student | `/me/checkout…`, `/me/payments`, `/me/receipts/{id}` (their own only) |

The policy names are `view-students`, `view-leads`, `edit-leads`, `collect-fees`, `see-revenue` and `manage-staff`. Creating a batch, adding students (one or into a batch) and the payment settings are **Admin only**. The students import needs `manage-staff`; the leads import needs `edit-leads` (both use `POST /admin/imports`, see the end of this page).

## How it works

- **Phone numbers.** A lead's phone is stored as 10 digits and shown masked (`98•••• 3210`). `POST /crm/leads/{id}/reveal-phone` returns it and writes who looked, and when, in a table nobody can change. One phone number is one lead.
- **Stages.** `new → contacted → demo-booked → negotiation → admitted | lost`. Every move is on the lead's timeline. `lost` needs a `lostReason` (`another-institute`, `fees-too-high`, `not-interested`, `unreachable`, `moved-city`, `other`). `other` also needs `lostNote`.
- **Admission.** Moving a lead to `admitted` makes a student in one step: the student account (signs in with the lead's Gmail, so the lead needs an email first), the batch seat if `batchId` was sent, the batch's series, and a **fee plan** from the lead's quote. It cannot be undone. The Gmail must not belong to another institute or a staff member (`LEAD_EMAIL_TAKEN`).
- **Quote.** `courseFee`, `scholarshipPercent` (0 to 100) → `payable`. `admissionPayment` is paid at admission; the rest is split into `instalmentCount` instalments. When the form leaves the plan open, the default is: payable under ₹20,000 → one payment; under ₹60,000 → half at admission (to the nearest ₹500) and 2 instalments; above that → 40% (to the nearest ₹1,000) and 3 instalments.
- **Fee status.** `paid-in-full`, `overdue` (an instalment is past its due date), `due-soon` (due in the next 7 days) or `on-track`.
- **Money received at the desk** goes to the oldest open instalment first and a receipt is issued. A part payment leaves the instalment open. Writing down more than the balance is refused.
- **Online payments.** The student asks for a checkout (`POST /me/checkout`), the app opens Razorpay's window with the values returned, and when the student pays, the app calls `POST /me/checkout/verify` with the three values Razorpay's window hands back. The server checks the signature with the institute's secret before giving anything. If the student closes the browser after paying, Razorpay's **webhook** gives the same result a little later. Both paths are safe to repeat: a payment is applied once.
- **Yearly plans bought online.** `GET /exam-plans/{id}/quote?coupon=` gives the price (`planId`, `name`, `price`, `discount`, `payable`, `couponCode?`). The student gets the plan on payment; buying it again starts when the current one ends. A refund takes the plan away. An Admin adds a coupon with `POST /admin/exam-plans/{id}/coupons`; it works on that plan only.
- **Series bought online.** The student gets the series on payment, at the price (and coupon) the server worked out when the checkout was opened. The client never sends a price.
- **Course fee paid online.** The amount goes to the instalments in order, like a desk payment. `amount` is optional (the next instalment's open amount is used), has at most two decimals, and cannot be more than what is still due.
- **GST.** The institute's GSTIN, address, state and SAC code are on its profile (Module 1). A GST-registered institute issues a **tax invoice**; the tax is taken out of the total (prices include GST) and split into CGST + SGST when the student's state is the institute's state, otherwise IGST. An institute without a GSTIN issues a plain **receipt**. A refund issues a **credit note** with its own number. Numbers run in a sequence per institute, per financial year (April to March) and per document type, for example `R/2627/000042` (receipt), `INV/2627/000042` (tax invoice) and `CN/2627/000003` (credit note); `2627` is April 2026 to March 2027, and the count starts again at 1 each year.
- **Refunds.** A whole payment is given back. An online payment is returned through Razorpay first, then the books are updated and the credit note issued. A desk payment is only recorded (the cash is returned at the desk). A refunded fee payment re-opens its instalments; a refunded series payment removes the student's access to the series.
- **Razorpay keys.** Each institute enters its own key id, key secret and webhook secret. The secrets are encrypted with AES-256-GCM using a key that is **not in the database or in code**: it is `Payments__Keys__1` in the environment (or a user secret). They are never sent back, only `keySecretSet` and `webhookSecretSet`. Saving them asks Razorpay to accept them first.

### Setting up online payments for an institute

1. The platform operator sets `Payments__Keys__1` (`openssl rand -base64 32`), `Payments__CurrentKeyVersion=1` and `Payments__PublicApiUrl=https://api.example.com` (no slash at the end).
2. The institute admin calls `PUT /crm/payment-settings` with their Razorpay key id and secrets, with `enabled: true`.
3. In Razorpay's dashboard, under Webhooks, the admin pastes the `webhookUrl` from `GET /crm/payment-settings`, uses the same webhook secret, and turns on **payment.captured**, **order.paid** and **payment.failed**.

## Errors

The usual shape: `{ "code", "message", "details?", "traceId" }`.

| Status | Codes |
|---|---|
| 400 | `PAYMENT_SIGNATURE_INVALID` |
| 401 / 403 | not signed in or not allowed; `WEBHOOK_SIGNATURE_INVALID` (webhook only) |
| 404 | `INSTITUTE_NOT_FOUND`, `LEAD_NOT_FOUND`, `FOLLOW_UP_NOT_FOUND`, `BATCH_NOT_FOUND`, `STUDENT_NOT_FOUND`, `FEE_PLAN_NOT_FOUND`, `PAYMENT_NOT_FOUND`, `RECEIPT_NOT_FOUND`, `SERIES_NOT_FOUND` |
| 409 | `ALREADY_ADMITTED`, `LEAD_NEEDS_EMAIL`, `LEAD_EMAIL_TAKEN`, `FEE_PLAN_EXISTS`, `QUOTE_INVALID`, `LEAD_CLOSED`, `BATCH_FULL`, `PAYMENTS_NOT_ENABLED`, `PAYMENT_NOT_PENDING`, `PAYMENT_NOT_REFUNDABLE` |
| 422 | `VALIDATION_FAILED` (with `details` by field, for example `phone`, `amount`, `name`, `keySecret`), `COUPON_INVALID`, `RAZORPAY_KEYS_INVALID` |
| 429 | `RATE_LIMITED` (checkout, webhook, imports) |
| 502 | `PAYMENT_GATEWAY_ERROR` (Razorpay could not be reached, refused the request or answered badly; the message says which) |

## Leads and follow-ups (policy `view-leads` to read, `edit-leads` to change)

| Method and route | Body | Answer |
|---|---|---|
| `GET /crm/leads?search=&counsellorId=&exam=&source=&followUpDue=` | | `200` LeadList |
| `GET /crm/leads/{id}` | | `200` LeadDetail |
| `POST /crm/leads/{id}/reveal-phone` | | `200` `{ phone }` |
| `GET /crm/leads/{id}/events` | | `200` LeadEvent[] (newest first) |
| `POST /crm/leads` | CreateLead | `201` LeadDetail |
| `PUT /crm/leads/{id}/stage` | `{ stage, lostReason?, lostNote?, batchId? }` | `200` LeadSummary (an admitted lead has no `studentId` here: read the lead to get it) |
| `PUT /crm/leads/{id}/quote` | `{ courseFee, scholarshipPercent, admissionPayment, instalmentCount }` | `200` LeadDetail |
| `POST /crm/leads/{id}/events` | `{ kind: "note"\|"call", text, outcome?, minutes? }` | `201` LeadEvent |
| `GET /crm/counsellors` | | `200` `[{ id, name }]` |
| `GET /crm/follow-ups?weekStart=2026-11-30&counsellorId=` | | `200` FollowUpBoard |
| `POST /crm/leads/{leadId}/follow-ups` | `{ kind, dueAt, note? }` | `201` FollowUp |
| `POST /crm/follow-ups/{id}/done` | | `200` FollowUp |

`search` matches the name, and the phone when at least 3 digits are typed. `exam` is the family (`jee`, `neet`, `upsc`, `ssc`, `banking`). `source` is one of `instagram`, `facebook`, `website`, `walk-in`, `referral`, `google`. Follow-up `kind` is `call`, `chat`, `visit` or `demo-class`. The list is not paged.

### `GET /crm/leads`

```json
{
  "items": [ {
    "id": "0198...", "name": "Rohan Mehta", "phoneMasked": "98•••• 1234",
    "interest": { "programId": "jee-main", "targetYear": 2027, "level": "class-12" },
    "exam": "jee", "source": "instagram", "stage": "demo-booked", "payable": 108000,
    "counsellorId": "0198...", "counsellorName": "Neha Kapoor",
    "nextFollowUpAt": "2026-12-06T10:30:00+05:30", "createdAt": "2026-12-01T09:12:00+00:00"
  } ],
  "counts": {
    "byStage": { "new": 14, "contacted": 9, "demo-booked": 6, "negotiation": 4, "admitted": 31, "lost": 12 },
    "open": 33, "potentialFees": 2810000, "followUpDue": 5
  }
}
```

A lost lead also has `lostReason` and `lostNote`. `targetYear` is `null` for exams that run every year (SSC CGL, Bank PO).

### `GET /crm/leads/{id}` (extra fields over the list)

```json
{
  "id": "0198...", "name": "Rohan Mehta", "phoneMasked": "98•••• 1234", "stage": "negotiation",
  "email": "rohan.mehta@gmail.com", "city": "Kota", "parentName": "Sunil Mehta",
  "preferredBatch": "JEE 2027 · Morning", "referredBy": null, "whatsappOptIn": true,
  "quote": {
    "courseFee": 120000, "scholarshipPercent": 10, "payable": 108000,
    "admissionPayment": 40000, "instalmentCount": 3,
    "schedule": [
      { "no": 0, "amount": 40000, "dueOn": null },
      { "no": 1, "amount": 22666.67, "dueOn": "2027-01-05" },
      { "no": 2, "amount": 22666.67, "dueOn": "2027-02-05" },
      { "no": 3, "amount": 22666.66, "dueOn": "2027-03-05" }
    ]
  },
  "nextFollowUp": { "id": "0198...", "leadId": "0198...", "leadName": "Rohan Mehta", "kind": "call", "dueAt": "2026-12-06T10:30:00+05:30", "note": "Send the fee sheet", "done": false, "counsellorId": "0198...", "counsellorName": "Neha Kapoor", "interest": { "programId": "jee-main", "targetYear": 2027, "level": "class-12" } },
  "studentId": null
}
```

The instalment amounts add up exactly to `payable − admissionPayment`; the last one takes the rounding.

### `POST /crm/leads`

```json
{
  "name": "Rohan Mehta", "phone": "+91 98765 01234", "email": "rohan.mehta@gmail.com", "city": "Kota",
  "parentName": "Sunil Mehta", "programId": "jee-main", "level": "class-12", "targetYear": 2027,
  "source": "instagram", "referredBy": null, "preferredBatch": "JEE 2027 · Morning",
  "counsellorId": "0198...", "courseFee": 120000, "whatsappOptIn": true,
  "followUpAt": "2026-12-06T10:30"
}
```

The phone may be typed with `+91`, spaces or dashes. A second lead with the same number is `422` on `phone`, naming the lead that has it. When `followUpAt` is sent, a call follow-up is booked in the same step.

### `PUT /crm/leads/{id}/stage`

```json
{ "stage": "admitted", "batchId": "0198..." }
```
```json
{ "stage": "lost", "lostReason": "fees-too-high", "lostNote": "Joined a cheaper batch nearby" }
```

Moving to the stage a lead is already in succeeds without a new timeline line. An admitted lead cannot be moved again (`ALREADY_ADMITTED`).

### Timeline events

`code` tells the screen how to write the line; `params` holds the details; `text` is what the staff member typed.

| `code` | `params` | `text` |
|---|---|---|
| `created` | `source`, `referredBy?` | |
| `stage-changed` | `from`, `to`, `reason?` (when lost) | the lost note, when lost |
| `quote-updated` | `payable` | |
| `note` | none | what the staff member wrote |
| `call` | `outcome`, `minutes` | what the staff member wrote |
| `follow-up-scheduled` | `kind`, `at` | |
| `follow-up-done` | `kind` | |

Admission is a `stage-changed` line with `to: "admitted"`. Looking at a phone number is written in its own table (who and when), not on the timeline. `whatsapp-sent` lines arrive with Module 7.

```json
{ "id": "0198...", "leadId": "0198...", "code": "call", "params": { "outcome": "spoke", "minutes": 7 },
  "text": "Father wants a scholarship letter.", "at": "2026-12-05T10:42:00+00:00", "byName": "Neha Kapoor" }
```

### `GET /crm/follow-ups`

```json
{
  "weekStart": "2026-11-30", "weekEnd": "2026-12-06",
  "week": [ { "id": "0198...", "leadId": "0198...", "leadName": "Rohan Mehta", "kind": "call", "dueAt": "2026-12-05T16:00:00+05:30",
              "note": "", "done": false, "counsellorId": "0198...", "counsellorName": "Neha Kapoor",
              "interest": { "programId": "jee-main", "targetYear": 2027, "level": "class-12" } } ],
  "attention": [ ],
  "counts": { "overdue": 2, "dueToday": 3, "thisWeek": 11 }
}
```

`week` lists every follow-up in the week, done or not. `attention` lists the open ones that are late or due today, whatever week they fall in, late first. Every counsellor's follow-ups are returned unless `counsellorId` is sent (the screen decides what to send). Follow-ups of a lead that has joined or been lost are left out unless they were already done.

## Batches (`view-students` to read, Admin to change)

| Method and route | Body | Answer |
|---|---|---|
| `GET /admin/batches` | | `200` `{ items: Batch[], totalStudents }` |
| `GET /admin/batches/{id}` | | `200` BatchDetail |
| `POST /admin/batches` | `{ name, exam, schedule, startsOn?, teacherName, seats, feePerStudent, seriesIds[] }` | `201` Batch |
| `POST /admin/batches/{id}/students` | `{ emails: ["a@gmail.com"] }` | `200` `{ added, notFound[], alreadyInBatch[] }` |

```json
{ "id": "0198...", "name": "JEE 2027 · Morning", "exam": "jee", "schedule": "Mon–Sat · 8:00–12:00",
  "teacherName": "R. K. Verma", "seatsFilled": 52, "seats": 60, "feePerStudent": 120000, "startsOn": "2026-04-06",
  "avgAttendance": 0, "avgPercentile": 74.2,
  "series": [ { "id": "0198...", "name": "JEE Main 2027 Test Series" } ],
  "recentStudents": [ { "id": "0198...", "name": "Aarav Sharma", "joinedOn": "2026-11-28" } ] }
```

Putting students into a batch is **all or nothing**: when it has no room for them all, nobody is moved and the answer is `409 BATCH_FULL`. A student moves out of their old batch, and gets the series of the new one. Batch names are unique per institute (`422` on `name`). `avgAttendance` is 0 until attendance exists.

## Students (`view-students` to read, Admin to add)

| Method and route | Body | Answer |
|---|---|---|
| `GET /admin/students?batchId=&seriesId=&city=&status=&search=&sort=&order=&page=&pageSize=` | | `200` StudentPage |
| `GET /admin/students/export?…the same filters` | | `200` CSV (every match, not one page) |
| `POST /admin/students` | `{ name, email, phone?, city?, batchId?, seriesIds[] }` | `201` Student |

`sort` is `name`, `city`, `testsTaken`, `avgPercentile` or `lastActiveAt`; `order` is `asc` or `desc`; `status` is `active`, `invited` (never signed in) or `inactive`. The page answer has `items`, `total`, `page`, `pageSize`, `totals { students, activeLast7Days }` and `cities[]`.

```json
{ "id": "0198...", "name": "Aarav Sharma", "email": "aarav.sharma@gmail.com", "phone": "9876543210", "city": "Kota",
  "batchId": "0198...", "batchName": "JEE 2027 · Morning", "seriesNames": ["JEE Main 2027 Test Series"],
  "testsTaken": 12, "avgPercentile": 88.4, "lastActiveAt": "2026-12-04T17:20:00+00:00", "status": "active" }
```

A student is added with the Gmail they sign in with. An address that belongs to another institute or to a staff member is refused.

## Fees (`see-revenue` to read, `collect-fees` to write)

| Method and route | Body | Answer |
|---|---|---|
| `GET /crm/fees?batchId=&status=&search=&page=&pageSize=` | | `200` FeePage |
| `GET /crm/fees/export?…the same filters` | | `200` CSV |
| `GET /crm/fees/{studentId}` | | `200` FeePlan |
| `POST /crm/fees/{studentId}/payments` | `{ amount, mode, paidOn?, reference? }` | `201` FeePlan |

`mode` is `cash`, `upi`, `card`, `bank-transfer` or `cheque`. `amount` is in whole rupees. `paidOn` is required; it cannot be in the future (India's today) or more than a year back, and `reference` needs at least 4 characters for a cheque or bank transfer. The answer of a payment is the updated plan, with the new receipt.

```json
{
  "items": [ { "studentId": "0198...", "studentName": "Aarav Sharma", "batchId": "0198...", "batchName": "JEE 2027 · Morning",
               "totalFee": 108000, "paid": 62666.67, "balance": 45333.33,
               "next": { "no": 2, "amount": 22666.67, "dueOn": "2027-02-05" },
               "status": "on-track", "whatsappOptIn": true } ],
  "total": 84, "page": 1, "pageSize": 20,
  "summary": { "studentsOnPlans": 84, "collectedThisMonth": 412000, "paymentsThisMonth": 19, "dueThisWeek": 136000,
               "dueThisWeekStudents": 6, "overdue": 94000, "overdueStudents": 4, "totalBalance": 3120000 },
  "batches": [ { "id": "0198...", "name": "JEE 2027 · Morning" } ]
}
```

`summary` is for **everyone on a plan**, not for the page or the filters. `GET /crm/fees/{studentId}` has the same fields as a row, plus:

```json
{
  "instalments": [
    { "no": 0, "amount": 40000, "paidAmount": 40000, "dueOn": "2026-11-28", "paidOn": "2026-11-28", "receiptNos": ["R/2627/000041"], "status": "paid" },
    { "no": 1, "amount": 22666.67, "paidAmount": 10000, "dueOn": "2027-01-05", "receiptNos": ["R/2627/000058"], "status": "upcoming" }
  ],
  "payments": [
    { "paymentId": "0198...", "receiptId": "0198...", "receiptNo": "R/2627/000041", "amount": 40000, "paidOn": "2026-11-28",
      "mode": "cash", "reference": null, "recordedBy": "Meera Iyer", "status": "paid" }
  ]
}
```

An instalment's `status` is `paid`, `overdue`, `due-soon` or `upcoming`. A payment made through Razorpay shows its own method (`upi`, `card`…) as `mode`.

## Online payments, student side (role Student)

| Method and route | Body | Answer |
|---|---|---|
| `POST /me/checkout` | `{ kind: "series", seriesSlug, couponCode? }`, `{ kind: "plan", planId, couponCode? }` or `{ kind: "fee", amount? }` | `200` Checkout |
| `POST /me/checkout/verify` | `{ paymentId, razorpayOrderId, razorpayPaymentId, razorpaySignature }` | `200` PaymentResult |
| `POST /me/checkout/failed` | `{ paymentId, reason? }` | `204` |
| `GET /me/payments` | | `200` Payment[] (newest first) |
| `GET /me/receipts/{id}` | | `200` Receipt (the student's own only; another's is `404`) |

`checkout`, `verify` and `failed` are rate limited. `PAYMENTS_NOT_ENABLED` (409) when the institute has not turned online payments on. `COUPON_INVALID` (422) names the reason. A `failed` report does not close the payment: a later success for the same order still counts.

```json
// POST /me/checkout  { "kind": "series", "seriesSlug": "jee-main-2027", "couponCode": "WELCOME10" }
{ "paymentId": "0198...", "orderId": "order_Nx1A2b3C4d", "keyId": "rzp_test_AbCdEfGh123456",
  "amount": 1349, "amountPaise": 134900, "currency": "INR",
  "name": "Bright Future Academy", "description": "JEE Main 2027 Test Series",
  "prefill": { "name": "Aarav Sharma", "email": "aarav.sharma@gmail.com" } }
```

```json
// POST /me/checkout/verify
{ "paymentId": "0198...", "razorpayOrderId": "order_Nx1A2b3C4d", "razorpayPaymentId": "pay_Nx1A2b3C4e", "razorpaySignature": "9f2c...e1" }
// 200
{ "paymentId": "0198...", "status": "paid", "receiptId": "0198...", "receiptNumber": "INV/2627/000042" }
```

`GET /me/payments`:

```json
[ { "id": "0198...", "title": "JEE Main 2027 Test Series", "amount": 1349, "status": "paid", "method": "upi",
    "paidAt": "2026-12-05", "seriesSlug": "jee-main-2027", "receiptId": "0198...", "receiptNumber": "INV/2627/000042" } ]
```

`status` is `paid`, `failed`, `refunded` or `pending`.

## Receipts, the ledger, GST and refunds (`see-revenue` to read, `collect-fees` to refund)

| Method and route | Body | Answer |
|---|---|---|
| `GET /crm/payments?from=&to=&kind=&status=&search=&page=&pageSize=` | | `200` LedgerPage |
| `GET /crm/payments/export?…the same filters` | | `200` CSV |
| `GET /crm/payments/gst-summary?from=&to=` | | `200` GstSummary |
| `POST /crm/payments/{id}/refund` | `{ reason? }` | `200` `{ creditNoteNumber }` |
| `GET /crm/receipts/{id}` | | `200` Receipt |

The ledger defaults to the first of this month up to today. `kind` is `series` or `fee`; `status` is `paid` or `refunded`. The GST summary defaults to the financial year so far (April to March, India), grouped by month and document type. Credit notes are their own rows: take them off the invoices when filing.

```json
{ "items": [ { "paymentId": "0198...", "receiptId": "0198...", "receiptNumber": "INV/2627/000042", "studentName": "Aarav Sharma",
               "kind": "series", "description": "JEE Main 2027 Test Series", "amount": 1349, "taxable": 1143.22,
               "cgst": 102.89, "sgst": 102.89, "igst": 0, "mode": "online", "method": "upi", "reference": "pay_Nx1A2b3C4e",
               "status": "paid", "paidOn": "2026-12-05" } ],
  "total": 212, "page": 1, "pageSize": 50 }
```

```json
{ "from": "2026-04-01", "to": "2026-12-05",
  "rows": [ { "month": "2026-12", "docType": "tax-invoice", "documents": 41, "taxable": 51200.5, "cgst": 4608.05, "sgst": 4608.05, "igst": 0, "total": 60416.6 },
            { "month": "2026-12", "docType": "credit-note", "documents": 2, "taxable": 2286.44, "cgst": 205.78, "sgst": 205.78, "igst": 0, "total": 2698 } ] }
```

```json
{ "id": "0198...", "docType": "tax-invoice", "number": "INV/2627/000042", "issuedOn": "2026-12-05",
  "studentId": "0198...", "studentName": "Aarav Sharma", "description": "JEE Main 2027 Test Series",
  "total": 1349, "taxable": 1143.22, "gstRate": 18, "cgst": 102.89, "sgst": 102.89, "igst": 0, "placeOfSupply": "08",
  "seller": { "name": "Bright Future Academy", "gstin": "08AABCB1234C1Z5", "address": "Kota, Rajasthan", "stateCode": "08", "sacCode": "999293" },
  "mode": "online", "method": "upi", "reference": "pay_Nx1A2b3C4e" }
```

A credit note has `docType: "credit-note"` and `relatedNumber` (the invoice it takes back). `taxable + cgst + sgst + igst` equals `total` to the paisa.

### Refund notes

- A refund is for the **whole payment**. A part refund is not supported.
- When Razorpay accepts the refund but saving it in our database then fails, the books are not updated, and trying again finds Razorpay answering that the payment is already refunded. Look in Razorpay's dashboard, and ask support to fix the books; this is rare and is logged.
- A refund made in Razorpay's dashboard (not through this API) is **not** synced: the webhook ignores refund events. Refund from here.

## Institute payment settings (Admin)

| Method and route | Body | Answer |
|---|---|---|
| `GET /crm/payment-settings` | | `200` PaymentSettings |
| `PUT /crm/payment-settings` | `{ keyId, keySecret?, webhookSecret?, enabled }` | `200` PaymentSettings |

`keySecret` and `webhookSecret` may be left out to keep what is saved; the first time, both are needed to enable payments. `keyId` starts `rzp_test_` or `rzp_live_`. Razorpay is asked to accept the keys before anything is saved (`422 RAZORPAY_KEYS_INVALID` on `keySecret`). A missing encryption key on the server shows as `500` with the cause in the logs, never in the answer.

```json
{ "keyId": "rzp_test_AbCdEfGh123456", "keySecretSet": true, "webhookSecretSet": true, "isLive": false, "enabled": true,
  "webhookUrl": "https://api.example.com/api/v1/webhooks/razorpay/bright-future", "configured": true, "updatedAt": "2026-12-05T10:00:00+00:00" }
```

## Razorpay webhook (no sign-in)

`POST /webhooks/razorpay/{slug}`, `Content-Type: application/json`, body up to 256 KB, rate limited. The institute is the `slug` in the address, and `X-Razorpay-Signature` (HMAC-SHA256 of the exact body with that institute's **webhook secret**) is the proof that Razorpay sent it.

| Answer | When |
|---|---|
| `204` | handled, handled before (Razorpay's `X-Razorpay-Event-Id` is remembered), or an event we do not use |
| `401 WEBHOOK_SIGNATURE_INVALID` | wrong or missing signature, or the institute has not saved a webhook secret |
| `404 INSTITUTE_NOT_FOUND` | no institute with this slug |
| `5xx` | a failure on our side: Razorpay retries later, and the event is not marked as handled |

Handled events: `payment.captured` and `order.paid` (mark paid, issue the receipt, give the series or settle the instalments), and `payment.failed` (mark the attempt failed; a later success still counts). Every other event is acknowledged and ignored.

## Imports of students and leads

Both use the Module 2 routes: `GET /admin/imports/template?kind=students|leads&format=csv|xlsx`, `POST /admin/imports` (multipart `kind` + `file`), `POST /admin/imports/{id}/confirm`, `GET /admin/imports/{id}/errors`, `DELETE /admin/imports/{id}`. Up to 5,000 rows. The sheet is checked before anything is saved and checked again as it is saved.

- **Students** (`manage-staff`): `Name`, `Email` (Gmail), `Phone`, `City`, `Batch` (the batch's name). Rows with an email that already exists, repeated in the sheet, or for a full batch are reported, not saved. A batch that does not have room for the rows that pass fails the whole confirm (`409 BATCH_FULL`).
- **Leads** (`edit-leads`): `Name`, `Phone`, `Email`, `City`, `Parent name`, `Exam`, `Target year`, `Level`, `Source`, `Referred by`, `Preferred batch`, `Counsellor` (a counsellor's name), `Course fee`, `WhatsApp opt-in` (yes/no). Phone numbers that are already leads, or repeated in the sheet, are reported as duplicates. Leads from an import start at stage `new`.

## Settings to know about

| Setting | What |
|---|---|
| `Payments__Keys__1` | base64 of 32 random bytes; **env or user-secrets only**. Make one with `openssl rand -base64 32`. |
| `Payments__CurrentKeyVersion` | the version used to encrypt new secrets (default 1). To rotate: add `Payments__Keys__2`, set the current version to 2, and keep key 1 until every institute has saved its keys again. |
| `Payments__PublicApiUrl` | the public address of this API, for the webhook address. No slash at the end. |
| `Payments__RazorpayApiUrl` | Razorpay's API, `https://api.razorpay.com/v1/` by default. Changed only in tests. |

A background job, `payments-abandon`, runs every hour and marks a checkout that nobody paid within a day as `abandoned`. A payment that arrives for an abandoned order (the student paid late) is still accepted.
