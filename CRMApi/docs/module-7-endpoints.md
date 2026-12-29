# Module 7: WhatsApp messaging (templates, campaigns, reminders and replies)

Message templates, campaigns to a group of students, one-off messages to a lead and fee reminders to a student, with delivery numbers and "STOP" handling. All routes are under `/api/v1`, JSON is camelCase, dates are `yyyy-MM-dd`, times are ISO 8601 with an offset. A `DateTime` typed by staff ("2026-12-06T10:00") means **Indian time**.

**No real WhatsApp provider is built in.** The only provider is a stand-in that writes each message to the API log (with the phone masked) and says it was sent. Everything on this page works with it, so the screens and the queue can be tried end to end. A real provider is one more class that implements `IWhatsAppProvider` (submit a template, ask how its review went, send a message) and is registered in `Infrastructure/DependencyInjection.cs` in place of the stand-in.

## Who can do what

| Role | Can |
|---|---|
| InstituteAdmin | everything in this module |
| Counsellor | the WhatsApp screen (templates, campaigns), a message to a lead |
| Accounts | the fee reminder button only (policy `collect-fees`) |
| Teacher, Student | nothing here |

The policy for the WhatsApp screen is `send-whatsapp`. A message to a lead needs **both** `edit-leads` and `send-whatsapp` (it writes a line on the lead's timeline). A fee reminder needs `collect-fees`.

## How it works

- **Templates.** A template has a name (3 to 60 letters), a body (20 to 600 characters) and variables written in square brackets. Only six can be filled in: `[Student name]`, `[Batch name]`, `[Amount]`, `[Due date]`, `[Test name]` and `[Test time]`. Anything else in brackets is refused when the template is saved. When a template is saved or changed it goes to WhatsApp for approval and shows as `in-review` until WhatsApp answers (`approved` or `rejected` with a reason). A template cannot be changed while WhatsApp is still looking at it. Only an `approved` template can be sent.
- **The six templates every institute starts with.** The first time anybody touches the WhatsApp screen or a fee reminder, an institute with no templates at all gets six (`Fee reminder`, `Test reminder`, `Welcome`, `Result announcement`, `Demo class confirmation`, `Fee quote`), already approved, so it can send on day one. The template named by purpose `fee-reminder` is the text of the "Send reminder" button. An institute that has any template, even a deleted one, is never given these again. **With a real provider these six must be submitted again** (edit and save each one) so WhatsApp has really approved them.
- **Who a campaign can go to.** `overdue-fees` (students on a fee plan with an instalment past its due day), `all-students` (everyone not disabled) or `batch:<batch id>`. Only students with a 10-digit mobile number are counted, and a student who switched WhatsApp reminders off on the profile screen is left out. `GET /crm/whatsapp` lists the groups with how many people each holds and how many were left out (`skipped`).
- **Sending a campaign.** `when: "now"` saves the campaign and starts it at once, `"later"` starts it at `scheduledAt` (5 minutes to 180 days ahead, India time), `"draft"` only saves it (send it later with `POST …/send`). Starting a campaign writes **one message per person**, with the text already filled in from the plan, and puts the messages in a queue. A person who lacks a detail the template needs (a student with no due instalment for `[Due date]`, a student in no batch for `[Batch name]`) gets no message: they are counted as `skipped`, with the missing detail written on the message. Nothing is sent with a variable left in brackets.
- **The queue.** A background job takes the queued messages every minute, 50 at a time, up to 500 a run, four at the same moment. A message the provider cannot take for now is tried again after 1, 5, 15 and 60 minutes; the fifth failure marks it `failed`. A number the provider will never take (not on WhatsApp) fails at once. A message left half sent by a worker that stopped is put back after 10 minutes. **Delivery is at-least-once**: after a crash at the wrong moment a person can very rarely get the same message twice.
- **One-off messages** (a lead, a fee reminder) are sent while the request waits. If WhatsApp does not accept the message the request fails with `502 WHATSAPP_PROVIDER_ERROR` and nothing is written down, so the button can simply be pressed again.
- **A lead** gets the template only if they agreed to WhatsApp (`NO_CONSENT` otherwise) and have a number. Their name fills `[Student name]`, the batch they prefer fills `[Batch name]`, and the quote fills `[Amount]` (course fee less the scholarship). A line `whatsapp-sent` is added to the lead's timeline.
- **A fee reminder** uses the template with purpose `fee-reminder` and the student's own plan: `[Amount]` is what is still open on the first unpaid instalment and `[Due date]` its due day. A student who owes nothing gets `409 NOTHING_DUE`.
- **Counts on a campaign.** `sent` is every message the provider took, `delivered` and `read` come from WhatsApp's reports, `replied` counts people who wrote back, `failed` is messages given up on and `skipped` is people left out. A campaign still going out shows as `sent` with counts that grow. A cancelled campaign disappears from the list.
- **STOP.** When a family replies with exactly `STOP`, `UNSUBSCRIBE`, `CANCEL`, `END`, `QUIT` or `OPT OUT` (any case, punctuation ignored), WhatsApp reminders are switched off for that person (the lead's consent flag and the student's profile setting), and their queued messages are dropped. A longer sentence that happens to contain "stop" changes nothing. The reply is kept either way.
- **Reports from WhatsApp.** The provider (or a relay in front of it) calls the webhook below. A report that arrives before the worker has written down the provider's id for the message is ignored; the provider normally retries.

## Errors

The usual shape: `{ "code", "message", "details?", "traceId" }`.

| Status | Codes |
|---|---|
| 401 / 403 | not signed in or not allowed; `WEBHOOK_SIGNATURE_INVALID` (webhook only) |
| 404 | `INSTITUTE_NOT_FOUND` (webhook), `TEMPLATE_NOT_FOUND`, `CAMPAIGN_NOT_FOUND`, `LEAD_NOT_FOUND`, `FEE_PLAN_NOT_FOUND` (a student with no fee plan) |
| 409 | `TEMPLATE_IN_REVIEW`, `TEMPLATE_NOT_APPROVED`, `CAMPAIGN_NOT_DRAFT`, `CAMPAIGN_ALREADY_SENT`, `NO_CONSENT`, `NO_PHONE`, `NOTHING_DUE`, `DETAILS_MISSING` (with `details.template` naming the missing variables) |
| 422 | `VALIDATION_FAILED` with `details` by field: `name` (also "this name is already used"), `body` (too short, too long, brackets that do not pair up, a variable that cannot be filled, named in the message), `templateId`, `audience` (unknown group, or nobody in it agreed), `when`, `scheduledAt`, `body`/`events` on the webhook |
| 429 | `RATE_LIMITED` (webhook) |
| 502 | `WHATSAPP_PROVIDER_ERROR` (WhatsApp did not take the message; a permanent refusal says why, for example "This number is not on WhatsApp.") |

## The WhatsApp screen (policy `send-whatsapp`)

| Method and route | Body | Answer |
|---|---|---|
| `GET /crm/whatsapp` | | `200` Overview |
| `POST /crm/whatsapp/templates` | `{ name, body }` | `201` Template |
| `PUT /crm/whatsapp/templates/{id}` | `{ name, body }` | `200` Template (back to `in-review`) |
| `POST /crm/whatsapp/campaigns` | `{ name, templateId, audience, when, scheduledAt? }` | `201` Campaign |
| `POST /crm/whatsapp/campaigns/{id}/send` | | `200` Campaign (a draft, started now) |
| `POST /crm/whatsapp/campaigns/{id}/cancel` | | `204` |

`when` is `now`, `later` or `draft`. `scheduledAt` is needed for `later` and is India time, for example `"2026-12-06T10:00"`.

### `GET /crm/whatsapp`

The latest 50 campaigns, newest first.

```json
{
  "templates": [
    {
      "id": "0198a1b2-0001-7000-8000-000000000001",
      "name": "Fee reminder",
      "body": "Hello [Student name], your fee instalment of [Amount] is due on [Due date]. Please pay at the institute office or online. Ignore this message if you have already paid.",
      "variables": ["Student name", "Amount", "Due date"],
      "status": "approved",
      "usedCount": 12,
      "submittedOn": "2026-12-01",
      "suggestedAudience": "overdue-fees"
    },
    {
      "id": "0198a1b2-0001-7000-8000-000000000009",
      "name": "Result promise",
      "body": "Join us: selection is guaranteed for every student of our new batch.",
      "variables": [],
      "status": "rejected",
      "usedCount": 0,
      "submittedOn": "2026-12-04",
      "rejectionReason": "WhatsApp does not allow templates that promise results."
    }
  ],
  "campaigns": [
    {
      "id": "0198a1b2-0002-7000-8000-000000000001",
      "name": "Fee reminder for overdue students",
      "templateId": "0198a1b2-0001-7000-8000-000000000001",
      "templateName": "Fee reminder",
      "audienceKey": "overdue-fees",
      "recipients": 40,
      "scheduledAt": "2026-12-05T15:00:00+05:30",
      "sent": 38,
      "delivered": 30,
      "read": 20,
      "replied": 5,
      "failed": 2,
      "skipped": 3,
      "status": "sent"
    },
    {
      "id": "0198a1b2-0002-7000-8000-000000000002",
      "name": "Welcome to JEE 2027",
      "templateId": "0198a1b2-0001-7000-8000-000000000003",
      "templateName": "Welcome",
      "audienceKey": "batch:0198a1b2-0003-7000-8000-000000000001",
      "audienceName": "JEE 2027 · Kota",
      "recipients": 55,
      "scheduledAt": "2026-12-06T10:00:00+05:30",
      "status": "scheduled"
    }
  ],
  "audiences": [
    { "key": "overdue-fees", "recipients": 12, "skipped": 2 },
    { "key": "all-students", "recipients": 210, "skipped": 9 },
    { "key": "batch:0198a1b2-0003-7000-8000-000000000001", "name": "JEE 2027 · Kota", "recipients": 55, "skipped": 1 }
  ]
}
```

`status` of a template is `approved`, `in-review` or `rejected` (`rejectionReason` only when rejected). `status` of a campaign is `draft`, `scheduled` or `sent`. The counts are left out of a draft or a scheduled campaign. `audienceName` is there for a batch only. `recipients` is how many messages the campaign was written for; `skipped` of an audience is how many were left out of that count.

### `POST /crm/whatsapp/templates`

```json
{ "name": "Test reminder", "body": "Hello [Student name], your test [Test name] is on [Test time]. Please sign in a few minutes early." }
```

`201` Template, with `status: "in-review"`. `Location` points at the screen. A name already used by another template of the institute answers `422` with `details.name`.

### `POST /crm/whatsapp/campaigns`

```json
{
  "name": "Fee reminder for overdue students",
  "templateId": "0198a1b2-0001-7000-8000-000000000001",
  "audience": "overdue-fees",
  "when": "later",
  "scheduledAt": "2026-12-06T10:00"
}
```

`201` Campaign (`status: "scheduled"`, `recipients` filled in). With `when: "now"` the campaign is already being written out when the answer arrives; the first messages leave within seconds. A template that is not `approved` answers `409 TEMPLATE_NOT_APPROVED`; a group nobody in agreed to answers `422` with `details.audience`.

### Cancel

`POST …/cancel` on a draft or scheduled campaign drops it. On one that is already going out it keeps what was sent and stops the rest. On a finished one it answers `409 CAMPAIGN_ALREADY_SENT`.

## One message to a lead (policies `edit-leads` and `send-whatsapp`)

| Method and route | Body | Answer |
|---|---|---|
| `POST /crm/leads/{id}/whatsapp` | `{ templateId }` | `201` LeadEvent |

```json
{
  "id": "0198a1b2-0004-7000-8000-000000000001",
  "leadId": "0198a1b2-0005-7000-8000-000000000001",
  "code": "whatsapp-sent",
  "params": { "template": "Fee quote" },
  "text": "Hello Rohan Mehta, here is your fee quote for JEE 2027 · Kota: ₹1,08,000 for the whole course. Call us to book your seat.",
  "at": "2026-12-05T10:02:11+00:00",
  "byName": "Neha Kapoor"
}
```

The event has the same shape as the other lead events (`GET /crm/leads/{id}/events`).

## A fee reminder (policy `collect-fees`)

| Method and route | Body | Answer |
|---|---|---|
| `POST /crm/fees/{studentId}/reminder` | | `200` ReminderResult |

```json
{
  "studentName": "Rahul Verma",
  "message": "Hello Rahul Verma, your fee instalment of ₹36,000 is due on 12 Dec 2026. Please pay at the institute office or online. Ignore this message if you have already paid."
}
```

Amounts are written with Indian digit grouping and a rupee sign, paise only when there are some (`₹1,08,000`, `₹36,000.50`). The send counts toward the template's `usedCount`.

## The webhook (no sign-in)

| Method and route | Body | Answer |
|---|---|---|
| `POST /webhooks/whatsapp/{institute slug}` | Events, signed | `204` |

The request carries no `X-Tenant` header: the institute is the slug in the address. The proof that WhatsApp sent it is the header **`X-Pariksha-Signature`**, the lowercase hex HMAC-SHA256 of the **exact bytes of the body** with the platform's `WhatsApp__WebhookSecret`. The signature is checked before the institute is looked up. A missing, wrong or unconfigured secret answers `401 WEBHOOK_SIGNATURE_INVALID`. The body is limited to 1 MB and 500 events, and the route is rate limited.

```json
{
  "events": [
    { "type": "status", "providerMessageId": "wamid.HBgM...", "status": "delivered", "at": "2026-12-05T09:30:12Z" },
    { "type": "status", "providerMessageId": "wamid.HBgM...", "status": "read", "at": "2026-12-05T09:41:03Z" },
    { "type": "status", "providerMessageId": "wamid.HBgM...", "status": "failed", "error": "Number not on WhatsApp", "at": "2026-12-05T09:30:12Z" },
    { "type": "reply", "id": "evt-81723", "from": "9876543210", "text": "STOP", "at": "2026-12-05T09:45:00Z" }
  ]
}
```

- `status` is `delivered`, `read` or `failed`. A status only moves forward (a late `delivered` after `read` changes nothing), and a time in the future is capped at now.
- `reply.id` makes a repeated reply count once; without it every call stores a new reply.
- Events of an unknown type, a status we do not know, or about a message we never sent are accepted and ignored, so the provider does not retry them.
- Making a signature to test with (bash): `printf '%s' "$BODY" | openssl dgst -sha256 -hmac "$WHATSAPP_WEBHOOK_SECRET" -hex | sed 's/^.* //'`.

## Differences from the React mock

| React app (mock) | API |
|---|---|
| audience keys `group:overdue`, `group:all`, `group:<batch>` | `overdue-fees`, `all-students`, `batch:<batch id>` |
| campaign `status` `draft`, `scheduled`, `sent` | the same three, but a campaign being written out shows as `sent` and a cancelled one is not listed |
| a message with a missing detail is sent with the bracket left in | the person is skipped, counted in `skipped` |
| campaign counts `delivered`, `read`, `replied` | also `sent`, `failed` and `skipped`; `audienceKey` and (for a batch) `audienceName` are sent |
| no way to send a draft | `POST …/campaigns/{id}/send` and `…/cancel` |
| a template is `approved` at once | it is `in-review` until WhatsApp answers (45 seconds with the stand-in provider) |
| errors not shown | new codes `NO_CONSENT`, `NO_PHONE`, `NOTHING_DUE`, `DETAILS_MISSING`, `TEMPLATE_*`, `CAMPAIGN_*`, `WHATSAPP_PROVIDER_ERROR` |

## Turning it on

1. **Background jobs must be on** (`Hangfire__Enabled=true`, the default). Without them campaigns are saved but nothing is sent, because only the jobs write out and send the queue. One-off messages and reminders still work.
2. Set `WhatsApp__WebhookSecret` (`openssl rand -hex 32`; `scripts/setup-dev.ps1` makes one) and give the same secret to whoever calls the webhook. Leave it empty if no provider reports back: every report is then refused.
3. The settings under `WhatsApp` in `appsettings.json` need no change to start: `Provider` (only `fake`), `BatchSize` 50, `MaxMessagesPerRun` 500, `Concurrency` 4, `MaxAttempts` 5, `StaleMinutes` 10, and for the stand-in `Fake:ApprovalSeconds` 45 and `Fake:AutoDeliver` true.

### Trying the failure paths with the stand-in provider

| To see | Do |
|---|---|
| a template rejected | put the word "guaranteed" in its body |
| a message refused for good (`failed` at once) | a student or lead whose number ends in `0000` |
| a message that fails for now and is tried again after 1, 5, 15 and 60 minutes | a number ending in `9999` |
| `sent` only, no `delivered` count | `WhatsApp__Fake__AutoDeliver=false` |

## Known limits

- Delivery is at-least-once: a crash between the provider accepting a message and the database being updated can send it twice. The same holds when a one-off send succeeds and the database then fails; the message is not written down.
- The stand-in never reports `read` or a reply, so those counts stay empty until a real provider calls the webhook.
- The six starting templates are marked approved without WhatsApp having seen them. A real provider needs them submitted again.
- A report that reaches the webhook before the worker has written down the provider's message id is ignored.
- A campaign whose template was changed after the campaign was scheduled waits while the template is `in-review` and is dropped if the new text is `rejected`.
- The campaign list shows the latest 50.
