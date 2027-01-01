# Module 3: tests, series, pricing and access

Everything the React test builder, the tests table, the series screens, the public series pages and the pricing page need. All routes are under `/api/v1`. JSON is camelCase. Times are ISO 8601 with an offset; the server stores UTC.

Errors have one shape:

```json
{ "code": "TEST_NOT_READY", "message": "This test is not ready to schedule yet.", "details": { "test": ["Choose a date and time for the test to open."] }, "traceId": "00-4bf9..." }
```

| Status | When |
|---|---|
| 401 / 403 | not signed in / the role cannot do this |
| 404 | `TEST_NOT_FOUND`, `SERIES_NOT_FOUND`, `SUBSCRIPTION_NOT_FOUND` |
| 409 | `TEST_LOCKED`: the test is open or finished |
| 422 | `VALIDATION_FAILED` (`details` has a key per field), `TEST_NOT_READY` (`details.test`), `COUPON_INVALID` (`details.coupon`) |
| 429 | `RATE_LIMITED` |

## Who may call what

| Area | Routes | Who |
|---|---|---|
| Series, prices, coupons, manual access | `/admin/series...` | Admin |
| Cards of the pricing page | `/admin/pricing-plans...` | Admin |
| Tests and the series drop-down | `/admin/tests...`, `/admin/series/options` | the `publish-tests` permission: Admin and Teacher |
| Public series pages and plans | `/series...`, `/pricing-plans` | anyone. |
| Can I start this test? | `/tests/{id}/access` | Student |

## Series (admin)

| Method and route | Body | Answer |
|---|---|---|
| `GET /admin/series` | | `200` `{ items: AdminSeries[], summary }` |
| `POST /admin/series` | `{ name, exam, price, mrp, validityMonths }` | `201` AdminSeries, a draft |
| `PUT /admin/series/{id}` | `{ name, tagline, status }` (`draft` or `published`) | `200` AdminSeries |
| `PUT /admin/series/{id}/pricing` | `{ price, mrp, validityMonths, freeTestCount }` | `200` AdminSeries |
| `POST /admin/series/{id}/coupons` | `{ code, kind, value, endsOn?, maxUses? }` | `200` AdminSeries with the new coupon |
| `POST /admin/series/{id}/grants` | `{ emails, validUntil? }` | `200` `{ granted, extended, notFound }` |
| `DELETE /admin/series/{id}/grants/{studentId}` | | `204`, or `404 SUBSCRIPTION_NOT_FOUND` |

`GET /admin/series`:

```json
{
  "items": [{
    "id": "0198...", "slug": "jee-main-2027-test-series", "name": "JEE Main 2027 Test Series", "exam": "jee-main",
    "tagline": "Practice papers in the JEE Main pattern.", "testCount": 5, "freeTestCount": 1,
    "price": 2999, "mrp": 4999, "validityMonths": 12, "status": "published", "enrolled": 40,
    "features": ["Papers in the JEE Main pattern", "Rank and percentile after every test", "Written solution for every question"],
    "languages": ["en", "hi"], "testSummary": "3 full tests and 2 chapter tests",
    "nextTestAt": "2026-12-12T09:30:00+00:00",
    "coupons": [{ "code": "SAVE10", "percentOff": 10, "used": 3, "endsOn": "2026-12-31" }]
  }],
  "summary": { "seriesCount": 1, "enrolments": 40, "earnedThisYear": 119960 }
}
```

Rules:
- **Create:** name 5 to 100 characters and not already used (any case). `exam` is one of `jee-main`, `jee-advanced`, `neet-ug`, `upsc-prelims`, `ssc-cgl`, `bank-po`. Price from ₹1 to ₹10,00,000 with at most two decimals; MRP is not below the price; validity 1 to 36 months. The public address (`slug`) is made from the name and is made unique by the database.
- **Publish:** a series needs at least one scheduled, live or finished test before it can be published (`422`, key `status`).
- **Free tests:** `freeTestCount` is from 0 up to the number of tests (a series with no tests yet may make 1 free). The free ones are the earliest by opening date.
- **Coupon:** `code` is 4 to 16 letters and numbers, saved in capitals, and unique inside the institute. `kind` is `percent` (1 to 90) or `amount` (at least ₹1, and below the price). `endsOn` is the last day in India; the coupon stops at the end of that day (midnight IST). A coupon never takes a series below ₹1.
- **Grant:** up to 200 emails. Gmail dots and `+tags` are ignored when matching. A student who already has the series keeps the later end date (counted in `extended`). Without `validUntil` access lasts the series's length from today. `notFound` lists emails that are not students of this institute.

Example, add a coupon:

```http
POST /api/v1/admin/series/0198.../coupons
{ "code": "save500", "kind": "amount", "value": 500, "endsOn": "2026-12-31", "maxUses": 100 }
```

## Cards of the pricing page (admin)

| Method and route | Body | Answer |
|---|---|---|
| `GET /admin/pricing-plans` | | `200` every card in full, also what is hidden |
| `POST /admin/pricing-plans` | the body of the `PUT`, and `action` (`browse` or `buy`) | `201` the card, last on the page, or `409 PRICING_PLANS_FULL` when there are 12 |
| `PUT /admin/pricing-plans/{id}` | `{ name, tag, summary, price, priceNote, features: [{ text, shown }], highlighted, cta, visible, hiddenParts }` | `200` the card, or `404 PRICING_PLAN_NOT_FOUND` |

`hiddenParts` holds any of `tag`, `summary`, `price` and `button`. A hidden part may be empty; a part that shows may not. At most 12 lines, no two the same. A card cannot be deleted: switch it off with `visible`. Where its button leads (`action`) is chosen when it is made and cannot be changed. The prices here are only text on the page: what a series costs is its own price.

## Tests (admin)

| Method and route | Body or query | Answer |
|---|---|---|
| `GET /admin/series/options` | | `200` `[{ id, name, exam }]` |
| `GET /admin/tests` | `?status=&seriesId=&search=&page=&pageSize=` | `200` `{ items, total, page, pageSize }` |
| `GET /admin/tests/{id}` | | `200` TestDetail |
| `POST /admin/tests` | `{ test: TestDraft }` | `201` TestDetail, a draft |
| `PUT /admin/tests/{id}` | `{ test: TestDraft }` | `200` TestDetail |
| `submit`, `approve`, `request-changes`, `publish`, `close` | | see `module-9-endpoints.md` |
| `POST /admin/tests/{id}/questions` | `{ questionIds: [...] }` | `200` `{ added, alreadyInTest, noMatchingSection, sectionFull, notPublished }` |

`status` is `all`, `draft`, `to-check`, `approved`, `scheduled`, `live` or `ended`. The list shows live tests first, then what is coming up soonest, then finished tests. A closed or archived test is `ended`.

A `TestDraft`, the same shape the React builder holds:

```json
{
  "test": {
    "name": "JEE Main Full Test 1",
    "seriesId": "0198...",
    "exam": "jee-main",
    "opensAt": "2026-12-15T04:00:00+00:00",
    "durationMinutes": 180,
    "languages": ["en", "hi"],
    "timingMode": "overall",
    "rules": { "shuffleQuestions": true, "shuffleOptions": true, "warnOnTabSwitch": true, "tabSwitchLimit": 3, "showAnswersAfterTest": true, "allowPause": false },
    "sections": [
      { "id": "new-1", "name": "Physics", "subject": "Physics", "questionCount": 25, "questionIds": ["0198...", "0198..."] }
    ],
    "kind": "full", "closesAt": null, "endAtWindowClose": false, "accessMode": "series",
    "maxAttempts": 1, "resultsPolicy": "immediate", "batchIds": []
  }
}
```

The last row of fields is **optional** and not in the React app yet; leave them out and each takes its default (the kind is worked out from the sections; the window closes when one attempt would end; access is for the series; one attempt; results at once). A field left out on a later save keeps the value it had.

What a save does:
- **Draft:** `POST` and `PUT` accept an unfinished test (a name, an exam and a duration are enough). The marks come from the exam pattern, unless a section carries its own `marking` (below).
- **Schedule:** the same save, and then the test is opened to students at `opensAt`. If anything is missing the answer is `422 TEST_NOT_READY` and nothing is saved. `details.test` lists every problem in the React builder's words, for example `"Add 25 more Physics questions to schedule this test."`. The server adds two checks the screen cannot: every question must be published, and a test open to batches needs a batch.
- **Update:** a scheduled test that is saved again stays scheduled while it is complete, and goes back to a draft when the change leaves it short. A live or finished test answers `409 TEST_LOCKED`.
- **Questions:** each must belong to this institute, to the same exam group, and to the subject its section takes (a UPSC section takes any subject). A section keeps its id when its id is sent back; any other text gets a new id.
- **Marks of an earlier year:** a section may carry `marking`, one line for each type of question: `[{ "type": "multiple", "correct": 4, "wrong": -2, "partialPerOption": 1 }]`. `wrong` is zero or negative. `partialPerOption` is only for `multiple`: what each right option earns when only some of them are chosen. The marks have to be those of the exam pattern, of a paper in `PaperTemplates.cs`, or the ones the test was saved with; anything else is a `422` on `sections[i].marking`. Leave `marking` out and a saved section keeps its marks, and a new one takes the exam pattern's.
- **Several sections for one subject** (`Physics · Section 1`, `Physics · Section 2`): each takes only the types in its `marking`. Another type is a `422` on `sections[i].questionIds`.
- **"Answer any 5 of 10":** a section may carry `maxAttemptQuestions`: only the first that many answers count, in the order the student saw the questions, and `totalMarks` counts that many. It has to be smaller than `questionCount` and a number some paper of that exam used (`PaperTemplates.cs`), or the one saved; anything else is a `422`. It goes with `marking`: leave both out and a saved section keeps its limit.
- **Year and paper:** `examYear` (1950 to 2100) and `paperNo` (1 to 9, only with a year) say which earlier exam the test is made from. `examYear: 0` takes both away. Leave `examYear` out and both stay. The rows of `GET /admin/tests`, a `TestDetail` and the tests of a public series carry them when set. `GET /admin/tests?examYear=2018` lists the tests of one year.
- **Total marks:** each question at the marks of its section. A place still open counts at the section's marks, or at the exam's ratio of marks to questions when the section marks its types differently.
- **Add from the bank:** each question goes into the first section for its subject, and its type when the subject has several sections, that has room. Every question sent is counted once in the answer. Unknown ids are skipped silently.

A `TestDetail` is the draft above plus: `id`, `status` (`draft`, `scheduled`, `live` or `ended`), `registered`, `totalMarks`, `kind`, `closesAt`, `endAtWindowClose`, `accessMode`, `maxAttempts`, `resultsPolicy`, `batchIds`, `questions` (the rows for the builder table) and `marking` (marks for one question of each type in the exam pattern). Every saved section carries its own `marking`.

## Public pages

| Method and route | Answer |
|---|---|
| `GET /series` | `200` the published series, as `TestSeries` (no coupons) |
| `GET /series/{slug}` | `200` one series with `description` and `tests` (`id, name, kind, isFree, opensAt, questionCount, durationMinutes`), or `404 SERIES_NOT_FOUND` |
| `GET /series/{slug}/quote?coupon=SAVE10` | `200` `{ seriesId, price, discount, payable, couponCode? }`, or `422 COUPON_INVALID` |
| `GET /pricing-plans` | `200` the cards of the pricing page that are on. What an admin hid (`tag`, `summary`, `price` with `priceNote`, `cta`, single lines of `features`) is left out |

Coupon messages: `This coupon code is not valid.`, `This coupon is not valid for this series.`, `This coupon is no longer active.`, `This coupon is not active yet.`, `This coupon has expired.`, `This coupon has been used the maximum number of times.`

Quote example: a ₹2,999 series with `SAVE10` gives `{ "price": 2999, "discount": 299.9, "payable": 2699.1, "couponCode": "SAVE10" }`. Money is in rupees, GST included, with at most two decimals.

Rate limits (per IP): the catalogue 120 a minute, quotes 15 a minute.

## Can I start this test?

`GET /tests/{id}/access` (Student):

```json
{ "testId": "0198...", "canStart": true, "reason": "ok", "entitlement": "subscription",
  "opensAt": "2026-12-05T08:30:00+00:00", "closesAt": "2026-12-05T11:30:00+00:00", "durationMinutes": 180, "maxAttempts": 1 }
```

`reason` is `ok`, `not_open_yet`, `closed` or `not_entitled`. For `not_entitled` the answer also carries `seriesId`, the series to buy. A draft or an unknown test is `404 TEST_NOT_FOUND`. A student gets in when the test is free, or holds a valid subscription to its series, or is in a batch that was given the series. A test open to batches takes only the students of those batches. How many attempts a student has used is checked where the attempt starts (Module 4).

## Background jobs (Hangfire)

| Job | Every | What it does |
|---|---|---|
| `tests-sync-status` | minute | saves `live` and `closed` on tests the clock has moved on. The API already shows the right status without it, because it computes the status from the times. |
| `subscriptions-expire` | hour | marks subscriptions past their end date as expired |

Turn Hangfire off for one copy of the API with `Hangfire__Enabled=false`.

## Where this differs from the React mock

- `closesAt`, `kind`, `accessMode`, `maxAttempts`, `resultsPolicy`, `batchIds` and `endAtWindowClose` are new and optional. A batch in `batchIds` has to be one of the institute's: anything else is a `422` on `batchIds`. A batch deleted later may stay on a test that already has it.
- A series now has a `slug` (its public address), `testSummary` and `languages`, worked out from its tests.
- The mock let a test be saved with a duration under 5 minutes as a draft; so does the API. Scheduling needs 5.
- Test ids are GUIDs. `seriesId` in a draft is `""` until one is chosen.

## Database added

`test_series`, `series_coupons`, `tests`, `test_sections`, `test_section_rules`, `test_questions`, `test_batches`, `series_subscriptions`, `batch_series` (script `Tables/0010_series_and_tests.sql`) and about 30 routines. A test cannot be changed in the database once it is open (`PK020`), whatever the C# does. `test_batches` and `batch_series` get their foreign keys to `batches` in Module 6.
