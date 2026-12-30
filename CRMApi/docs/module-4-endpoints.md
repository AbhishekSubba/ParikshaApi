# Module 4: attempts

Everything the React test screens need once a student has picked a test: the instructions screen, starting, the paper, saving answers while the test runs, and submitting. All routes are under `/api/v1`, all are for a signed-in **Student**, and JSON is camelCase. Times are ISO 8601 with an offset; the server stores UTC.

Scoring, the result page, ranks and the leaderboard are Module 5. Submitting an attempt ends it and records why; it does not mark it yet.

Errors have the usual shape:

```json
{ "code": "ATTEMPT_SUBMITTED", "message": "This attempt has been submitted. Open the result instead.", "traceId": "00-4bf9..." }
```

| Status | When |
|---|---|
| 401 / 403 | not signed in / not a student, or `NOT_OPEN`, `TEST_CLOSED`, `NOT_ENTITLED` |
| 404 | `TEST_NOT_FOUND` (also a draft), `ATTEMPT_NOT_FOUND` (also another student's attempt) |
| 409 | `ALREADY_SUBMITTED`, `TEST_EMPTY`, `ATTEMPT_SUBMITTED`, `ATTEMPT_ENDED` |
| 422 | `VALIDATION_FAILED` (`details` has a key per field, such as `answers[0].selectedKeys`) |
| 429 | `RATE_LIMITED`: 120 requests a minute for each student |

## The flow

```
GET  /tests/{testId}/brief            the instructions screen, and whether Start works
POST /tests/{testId}/attempts         Start: the server sets the deadline
GET  /attempts/{attemptId}            the paper, saved answers, deadline and server clock
PUT  /attempts/{attemptId}/answers    save what changed, every few seconds
POST /attempts/{attemptId}/submit     submit with every answer
```

## Endpoints

| Method and route | Body | Answer |
|---|---|---|
| `GET /tests/{testId}/brief` | | `200` TestBrief |
| `POST /tests/{testId}/attempts` | `{ "language": "en" }` | `201` `{ attemptId }`, with a `Location` header |
| `GET /attempts/{attemptId}` | | `200` AttemptSession |
| `PUT /attempts/{attemptId}/answers` | `{ answers, tabSwitchCount }` | `200` `{ savedAt }` |
| `POST /attempts/{attemptId}/submit` | `{ answers, tabSwitchCount, reason }` | `200` `{ attemptId, submittedAt }` |

### `GET /tests/{testId}/brief`

```json
{
  "testId": "0198...", "name": "JEE Main 2027 · Full Test 01", "seriesLabel": "JEE Main 2027 Test Series",
  "opensAt": "2026-12-05T04:30:00+00:00", "durationMinutes": 180, "totalQuestions": 75, "totalMarks": 300,
  "timingMode": "overall",
  "sections": [{ "id": "0198...", "name": "Physics", "questionCount": 25 }],
  "marking": [
    { "type": "single", "correct": 4, "wrong": -1 },
    { "type": "numerical", "correct": 4, "wrong": -1 }
  ],
  "warnOnTabSwitch": true, "tabSwitchLimit": 3, "languages": ["en", "hi"],
  "canStart": true, "reason": "ok", "attemptId": "0198...", "finished": false
}
```

- `reason` is the one field the React type does not have yet. When `canStart` is false it says why: `not_open_yet`, `closed`, `not_entitled`, `limit_reached` or `no_questions`. Show it instead of a generic "cannot start".
- `canStart` is true when a new attempt may start **or** one is running and can be resumed. A running attempt resumes even after the window closed or the subscription ended: only its clock ends it.
- `attemptId` is the running attempt, or else the latest finished one. `finished` is true when there is a finished attempt and none is running. A student with attempts left sees `finished: true` and `canStart: true`: show the result and offer another go.
- A section with `maxAttemptQuestions` says "answer any N": only the first N answers count, in the order of this student's paper. It is left out when every answer counts. The sections of a running attempt carry it too.
- `marking` has one line for each distinct way a type of question is marked in the test. A test that marks single-answer questions differently in two sections has two `single` lines, and each of them has `sections`: the names of the sections it is about. A type marked in one way has no `sections`.
- `404 TEST_NOT_FOUND` for an unknown test or a draft.

### `POST /tests/{testId}/attempts`

Body `{ "language": "en" }` (`en` or `hi`, and the test must offer it). Returns `201 { "attemptId": "..." }`.

- If the student already has an attempt running, **that one is returned** and nothing new is made, so a double tap or a second device is safe.
- The deadline is `now + duration`, or the end of the window if the test is set to end there (`end_at_window_close`), whichever is earlier.
- If the previous attempt ran out of time without being submitted, it is submitted first and a fresh one then starts.
- Errors: `403 NOT_OPEN` (not open yet), `403 TEST_CLOSED` (window closed), `403 NOT_ENTITLED` (series not bought), `409 ALREADY_SUBMITTED` (all attempts used), `409 TEST_EMPTY`, `404 TEST_NOT_FOUND`, `422` (`details.language`).

### `GET /attempts/{attemptId}`

```json
{
  "attemptId": "0198...", "testId": "0198...", "testName": "JEE Main 2027 · Full Test 01", "seriesLabel": "JEE Main 2027 Test Series",
  "startedAt": "2026-12-05T04:35:00+00:00", "deadlineAt": "2026-12-05T07:35:00+00:00", "serverNow": "2026-12-05T04:41:12+00:00",
  "durationMinutes": 180, "language": "en",
  "sections": [{ "id": "0198...", "name": "Physics", "questionIds": ["0198...", "0198..."] }],
  "questions": [{
    "id": "0198...", "number": 1, "sectionId": "0198...", "type": "single",
    "stem": { "html": "<p>A satellite of mass m...</p>" },
    "options": [{ "key": "A", "text": { "html": "<p>...</p>" } }, { "key": "B", "text": { "html": "<p>...</p>" } }],
    "marking": { "correct": 4, "wrong": -1 },
    "language": "en"
  }],
  "passages": [{ "id": "0198...", "title": "The passage", "body": { "html": "<p>...</p>" } }],
  "answers": [{ "questionId": "0198...", "selectedKeys": ["B"], "numericText": "", "status": "answered", "timeSpentSeconds": 41 }],
  "tabSwitchCount": 1, "warnOnTabSwitch": true, "tabSwitchLimit": 3
}
```

- **The answer key is never sent.** No correct option, no solution, no numeric answer. The database function that builds the paper does not even read those columns, and a database test checks it.
- `serverNow` lets the browser correct its own clock. Count down to `deadlineAt` using the offset between `serverNow` and the browser's time.
- `questions` are in the order **this student** sees them. If the test shuffles questions, they are shuffled inside each section (never across sections), and the questions of one passage stay together in their original order. If it shuffles options, they are lettered A, B, C from the top in the shuffled order. The same attempt always gets the same paper, on any device, after a reload.
- **Answers use the letters the student saw.** `selectedKeys: ["C"]` means the third option on that student's screen. Module 5 turns it back into the question's own letter before marking.
- `number` is the position across the whole test from 1. `questions[].language` is always `en` for now: questions are stored in English only.
- `answers` is what the server has saved. The browser should merge its own unsaved changes over it.
- `404 ATTEMPT_NOT_FOUND` (also for another student's attempt). `409 ATTEMPT_SUBMITTED`: open the result instead. An attempt found past its deadline **and** the grace is submitted on the spot and reported as submitted.

### `PUT /attempts/{attemptId}/answers`

```json
{
  "answers": [
    { "questionId": "0198...", "selectedKeys": ["B"], "numericText": "", "status": "answered", "timeSpentSeconds": 41, "seq": 12 },
    { "questionId": "0198...", "selectedKeys": [], "numericText": "2.50", "status": "answered-marked", "timeSpentSeconds": 90, "seq": 12 }
  ],
  "tabSwitchCount": 2
}
```

Answer `{ "savedAt": "2026-12-05T04:41:12+00:00" }`.

- Send only what changed. Saving the same answer twice changes nothing, so retry freely.
- `selectedKeys`: letters `A` to `F`, each at most once. `numericText`: at most 40 characters, kept as typed. `status`: `not-visited`, `not-answered`, `answered`, `marked` or `answered-marked`. `timeSpentSeconds`: 0 to 86400. At most 600 answers, each question once, per request. A question that is not on the test refuses the whole request (`422`, `details.answers`) and nothing is saved.
- `seq` is **optional and new**. Number each save upward and send it. When two saves arrive in the wrong order, the one with the higher `seq` for a question wins. Leave it out and the last save to arrive wins. It is not sent back. (The React app does not send it yet: see the follow-ups.)
- Time spent only grows. The tab switch count only goes up.
- `409 ATTEMPT_SUBMITTED`: it was submitted already. `409 ATTEMPT_ENDED`: the clock and the grace are over; the attempt has been submitted with what was saved.
- A save is accepted until `deadlineAt` plus the test's grace (`submitGraceSeconds`, 10 by default).

### `POST /attempts/{attemptId}/submit`

```json
{ "answers": [ ...every answer... ], "tabSwitchCount": 3, "reason": "student" }
```

Answer `{ "attemptId": "...", "submittedAt": "2026-12-05T06:10:03+00:00" }`.

- `reason` is `student`, `timeout` or `tab-limit`. The server decides what is recorded: a submit after the deadline is always `timeout`, and `tab-limit` is believed only when the test has a limit and the count has reached it (otherwise it is recorded as `student`).
- The final answers are kept if they arrive before `deadlineAt` plus the grace. Later than that they are ignored and the attempt is submitted with what was saved earlier.
- `submittedAt` is never later than the deadline.
- **Safe to repeat.** A second call changes nothing and returns the first call's `submittedAt`. The same goes for a submit that races with the automatic one.

## When the browser is gone

Closing the tab does not stop the clock, and it does not leave an attempt open for ever.

- When an attempt starts, a background job is scheduled for `deadline + grace`. It submits the attempt as `timeout`.
- A sweep runs every minute (`attempts-sweep`) and submits any attempt past its deadline and grace, in case a scheduled job was lost.
- Both do nothing for an attempt that is already submitted, and nothing for one that still has time.
- With `Hangfire:Enabled=false` nothing is scheduled and the sweep does not run. An attempt is then submitted the next time the student, or the start call, touches it.

## What changed elsewhere

- **The answer-key lock is real.** A question on a test that has any attempt is locked: the database refuses to change its correct options, marks or type (`PK010`, `409 QUESTION_LOCKED`), and the question service saves a change as a new question, as Module 2 described.
- **`registered`** on the tests list now counts students who have started the test (a student who sits it twice counts once).
- Module 5 attaches to a submit through `IAttemptSubmittedHandler`. It runs once for each submit, after the submit is saved, and a failure in it does not undo the submit.

## Not in this module

- **Sectional timing** (`timingMode: "sectional"`, a clock for each section) is read and shown, but the server runs one clock for the whole test. A section does not lock itself when its time ends.
- **Hindi text.** Questions have no translations in the database yet, so every question comes back in English with `language: "en"`, whatever language the attempt asked for.
- **Pause** (`allowPause`) is not supported.
