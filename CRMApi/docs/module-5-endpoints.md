# Module 5: results, the student home and the admin dashboard

Scoring, ranks, the result report and the leaderboard; the student's own home screens; the admin home and analytics; reports about questions; and correcting an answer key after students have answered. All routes are under `/api/v1`, JSON is camelCase, times are ISO 8601 with an offset.

## How scoring works

- **When.** An attempt is scored the moment it is submitted (by the student, the timer or the sweep of Module 4). If that was missed, the result page scores it when the student opens it, and a job scores any submitted attempt without a score every five minutes (`results-sweep`). Scoring the same attempt twice gives the same marks.
- **Rules.** Single and passage questions are right only for exactly the right option. A multiple-answer question is right for exactly the right set, wrong if any chosen option is not right, and, when only some of the right ones are chosen, partly right (`partialPerOption` for each chosen option, never above the full marks) in a section that gives partial marks, otherwise wrong. A numerical answer is right within its tolerance (exact when the tolerance is 0). A skipped question gets the section's "unattempted" marks. In an "answer any N" section the first N answers, in the order the student saw them, count; the rest are left out and the section's maximum is its N largest marks.
- **Shuffled papers.** The letters a student saved are the letters shown on screen. They are turned back into the question's own letters before comparing, with the same shuffle that built the paper, and the result report shows the shown letters again.
- **Rank.** Higher score first, then less time, then earlier submit. Only each student's **first** submitted attempt is ranked; a second sitting is scored and shown with the place it would have had. Percentile follows the NTA rule: the share of first attempts scoring strictly lower.
- **Results policy.** A test's policy decides when results are visible: `immediate`, `after_window` (once the window has closed) or `manual` (after an admin releases them). Until then the report and the leaderboard answer `403 RESULT_NOT_PUBLISHED`. When a test does not show answers, the correct options, the solution and the numerical answer are left out of the report (the student's own answer and the outcome stay).

Errors have the usual shape: `{ "code", "message", "details?", "traceId" }`.

| Status | Codes |
|---|---|
| 401 / 403 | not signed in or the wrong role; `RESULT_NOT_PUBLISHED`; `ANSWERS_HIDDEN`; `NOT_ENTITLED` |
| 404 | `RESULT_NOT_FOUND` (also another student's attempt), `TEST_NOT_FOUND`, `QUESTION_NOT_FOUND`, `QUESTION_NOT_IN_ATTEMPT`, `ISSUE_NOT_FOUND`, `BATCH_NOT_FOUND` |
| 409 | `NOT_SUBMITTED`, `NO_CITY`, `NO_BATCH` (batches arrive with Module 6), `TEST_NOT_FINISHED`, `TEST_NOT_ENDED`, `KEY_UNCHANGED`, `QUESTION_NOT_LOCKED` |
| 422 | `VALIDATION_FAILED`, `KEY_INVALID` |
| 429 | `RATE_LIMITED` |

## Student endpoints (role Student)

| Method and route | Body | Answer |
|---|---|---|
| `GET /attempts/{attemptId}/result` | | `200` ResultReport |
| `GET /tests/{testId}/leaderboard?scope=all-india` | | `200` LeaderboardView |
| `POST /attempts/{attemptId}/questions/{questionId}/issues` | `{ category, note }` | `204` |
| `GET /me/dashboard` | | `200` StudentDashboard |
| `GET /me/series` | | `200` EnrolledSeries[] |
| `GET /me/series/{seriesId}/tests` | | `200` StudentTest[] |
| `GET /me/tests?status=completed` | | `200` StudentTest[] |
| `GET /me/bookmarks` | | `200` Bookmark[] |
| `POST /me/bookmarks` | `{ attemptId, questionId }` | `201` Bookmark |
| `DELETE /me/bookmarks/{bookmarkId}` | | `204` |
| `GET /me/profile` | | `200` StudentProfile |
| `PATCH /me/preferences` | any of `questionLanguage`, `whatsappReminders`, `showNameOnLeaderboard`, `weeklyEmail` | `200` StudentPreferences |

`GET /me/tests` accepts only `status=completed` (anything else is `400 STATUS_UNSUPPORTED`). 

### `GET /attempts/{attemptId}/result`

```json
{
  "attemptId": "0198...", "testId": "0198...", "testName": "JEE Main 2027 Test Series · Full Test 07",
  "seriesLabel": "JEE Main 2027", "seriesName": "JEE Main 2027 Test Series",
  "startedAt": "2026-12-05T04:30:00+00:00", "submittedAt": "2026-12-05T07:12:41+00:00",
  "submitReason": "student", "tabSwitchCount": 1, "durationMinutes": 180, "timeTakenSeconds": 9641,
  "score": 188, "maxScore": 300, "marksGained": 204, "marksLost": 16,
  "rank": 412, "totalStudents": 8430, "percentile": 95.11, "accuracy": 71.4,
  "totalQuestions": 75, "attempted": 63, "correct": 45, "partial": 0, "wrong": 18, "skipped": 12,
  "sections": [ { "id": "0198...", "name": "Physics", "score": 68, "maxScore": 100, "batchAverage": 52.4,
                  "correct": 17, "partial": 0, "wrong": 5, "skipped": 3, "timeSeconds": 3200 } ],
  "strongTopics": [ { "subject": "Chemistry", "topic": "Chemical Bonding", "correct": 4, "total": 4, "accuracy": 100 } ],
  "weakTopics":   [ { "subject": "Physics", "topic": "Rotational Motion", "correct": 1, "total": 3, "accuracy": 33.3 } ],
  "questions": [ {
    "id": "0198...", "number": 1, "sectionId": "0198...", "subject": "Physics", "topic": "Laws of Motion",
    "type": "single", "difficulty": "medium", "marking": { "correct": 4, "wrong": -1 },
    "stem": { "html": "<p>...</p>" }, "options": [ { "key": "A", "html": "..." } ], "passageId": null, "figure": null,
    "language": "en", "correctKeys": ["B"], "numericAnswer": null, "solution": { "html": "<p>...</p>" },
    "yourKeys": ["B"], "yourNumeric": "", "outcome": "correct", "marks": 4, "timeSeconds": 62, "bookmarkId": null
  } ],
  "passages": []
}
```

- Letters in `yourKeys` and `correctKeys` are the letters the student saw, and `options` are in the order the student saw them.
- `outcome` is `correct`, `partial`, `wrong` or `skipped`. A question left out by an "answer any N" limit reads as `skipped` with 0 marks. `batchAverage` is the average of the section over everyone who took the test.
- `alternateAnswers` lists the other answers that were accepted, `{ "keys": ["D"] }` or `{ "numeric": { "value": 3.14, "tolerance": 0.01 } }`, and is left out when there are none. `marksToAll` is true for a question that was dropped: everyone got its marks. One left blank stays `skipped`, with its full marks. In a section with "answer any N" only those who answered it get them.
- When the test hides answers, `correctKeys` is empty, `solution` is empty, `numericAnswer` is `null`, `alternateAnswers` is left out and `marksToAll` is false.
- Beyond the React type today: `partial`, `submitReason` values other than `student`, and `bookmarkId`.

### `GET /tests/{testId}/leaderboard?scope=`

```json
{
  "testId": "0198...", "testName": "JEE Main 2027 · Full Test 07", "scope": "all-india", "totalStudents": 8430,
  "you": { "rank": 412, "score": 188, "maxScore": 300, "percentile": 95.11 },
  "top":  [ { "rank": 1, "displayName": "A. K.", "city": "Kota", "score": 287, "isYou": false } ],
  "near": [ { "rank": 411, "displayName": "R. D.", "city": "Pune", "score": 188, "isYou": false },
            { "rank": 412, "displayName": "Sana Sheikh", "city": "Delhi", "score": 188, "isYou": true } ]
}
```

`scope` is `all-india` (default), `my-city` (`409 NO_CITY` when the student has no city) or `my-batch` (`409 NO_BATCH` until Module 6). `top` is the best five, `near` the rows next to the student when they are not in the top five. A name is shown in full only for the student's own row or for a student who turned on **show name on leaderboard**; otherwise it is initials. A copy is cached for about 20 seconds and made stale the moment any attempt of the test is scored.

### Live leaderboard (SignalR)

Connect to `/hubs/results` with the access token in the query string (`?access_token=...`), call `WatchTest(testId)`, and read the leaderboard again when the hub sends `LeaderboardChanged` with the test id. The hub carries no scores and only lets a connection join groups of its own institute. With `Redis:Enabled` the messages go through Redis, so any API instance can notify any browser. Call `UnwatchTest(testId)` when leaving the screen.

### Student home

```json
// GET /me/dashboard
{
  "nextTest": { "id": "0198...", "seriesId": "0198...", "seriesLabel": "JEE Main 2027", "name": "Full Test 09", "kind": "full",
                "status": "upcoming", "opensAt": "2026-12-07T04:30:00+00:00", "durationMinutes": 180, "totalMarks": 300,
                "attemptId": null, "score": null, "percentile": null },
  "resume": { "attemptId": "0198...", "testId": "0198...", "testName": "Full Test 08", "answered": 31, "totalQuestions": 75, "minutesLeft": 84 },
  "stats": { "testsTaken": 12, "avgPercentile": 88.4, "dayStreak": 4 },
  "percentileTrend": [ { "label": "Full Test 03", "value": 81.2 } ],
  "percentileChange": 2.6,
  "series": [ { "id": "0198...", "name": "JEE Main 2027 Test Series", "completedTests": 7, "totalTests": 30, "validTill": "2027-04-30", "avgPercentile": 88.4 } ]
}
```

`resume` and `nextTest` are `null` when there is nothing to show; `avgPercentile` and `percentileChange` are `null` until a score is visible. `dayStreak` counts consecutive India-time days with a finished test, ending today or yesterday. A `StudentTest` has `status` of `upcoming`, `live`, `in-progress` or `completed`, and `score` and `percentile` only when the result is visible.

### `POST /attempts/{attemptId}/questions/{questionId}/issues`

```json
{ "category": "wrong-key", "note": "I think the answer is C because the friction is kinetic." }
```

`category` is `wrong-key`, `wrong-solution`, `unclear`, `typo` or `other`; `note` is 10 to 1000 characters. `404 QUESTION_NOT_IN_ATTEMPT` when the question was not on the student's paper.

## Admin endpoints

| Method and route | Who | Body | Answer |
|---|---|---|---|
| `GET /admin/dashboard` | `publish-tests` | | `200` AdminDashboard |
| `GET /admin/analytics/tests` | `publish-tests` | | `200` AdminTestRow[] (finished tests) |
| `GET /admin/analytics/tests/{testId}?batchId=` | `publish-tests` | | `200` TestAnalytics |
| `GET /admin/question-issues?status=&category=&page=&pageSize=` | `edit-questions` | | `200` `{ items, total, page, pageSize }` |
| `POST /admin/question-issues/{issueId}/resolve` | `edit-questions` | | `204` |
| `POST /admin/questions/{questionId}/correct-key` | Admin | `{ correctKeys \| numericAnswer, numericTolerance?, alternateAnswers?, marksToAll?, solution?, reason }` | `200` `{ correctionId, attemptsToRescore, finished }` |
| `POST /admin/tests/{testId}/rescore` | `publish-tests` | | `200` `{ rescored, queued }` |
| `POST /admin/tests/{testId}/publish-results` | `publish-tests` | | `200` `{ testId }` |

### `GET /admin/dashboard`

```json
{
  "activeStudents": 1200, "joinedThisMonth": 80, "testsThisWeek": 5, "liveNow": 2, "scheduled": 3,
  "attemptRate": 78.5, "attemptRateChange": 4.5, "revenueThisMonth": 125000, "newEnrolments": 31,
  "upcomingTests": [ { "id": "0198...", "name": "Full Test 09", "status": "scheduled" } ],
  "attention": [ { "id": "att-import", "kind": "import-errors", "count": 12, "to": "/admin/questions/import" } ],
  "attemptsPerDay": [ { "date": "2026-12-04", "attempts": 310 } ]
}
```

`revenueThisMonth` is 0 for a role without `see-revenue`. `scheduled` is this week's tests that are not live. A teacher limited to some subjects sees the reports on those subjects only. `attention` lists only what needs attention (zero counts are left out).

### `GET /admin/analytics/tests/{testId}`

Answers `409 TEST_NOT_FINISHED` for a test still running, and `404 BATCH_NOT_FOUND` for an unknown `batchId`. The score chart has ten bands, each `ceil(totalMarks / 10)` wide from zero (lower when a student lost marks overall), with empty bands included; a score on the top edge counts in the last band.

### `POST /admin/questions/{questionId}/correct-key`

```json
{ "correctKeys": ["C"], "reason": "The printed key was B but the question asks about kinetic friction." }
```

or, for a numerical question, `{ "numericAnswer": 9.8, "numericTolerance": 0.05, "reason": "..." }`. Keys use the question's own letters. `alternateAnswers` (at most five) replaces the other accepted answers, and an empty list removes them; `marksToAll: true` drops the question, so everyone gets its marks. `solution` (`{ "html": "..." }`) replaces the solution in the same transaction, so students never read one that names the old answer; it is cleaned like every rich text, may not be blank, and does not count as a correction by itself (`409 KEY_UNCHANGED`: use the question editor). Left out, they stay as they are. With `alternateAnswers` or `marksToAll` sent, the main answer may be left out and stays too. Only for a question students have already answered (`409 QUESTION_NOT_LOCKED` otherwise: use the question editor). The old answer, the new one, who changed it and why are kept in an audit row. The affected attempts are scored again by a background job (`finished: false`); when background jobs are off, or nothing could be queued, they are scored inside the request (`finished: true`).

## Background jobs

| Job | When | What |
|---|---|---|
| `results-sweep` | every 5 minutes | scores submitted attempts that have no score |
| `RescoreJob` | on demand (3 tries) | scores attempts again after a key correction or `POST .../rescore` |

## Configuration

| Key | Environment variable | Notes |
|---|---|---|
| `Redis:Enabled` | `Redis__Enabled` | `true` keeps the leaderboard cache in Redis and adds the SignalR backplane. Default `false`: a cache inside the API process |
| `Redis:ConnectionString` | `Redis__ConnectionString` | for example `localhost:6379`. Required when enabled; set with user-secrets or an environment variable, never in a file |
| `Redis:KeyPrefix` | `Redis__KeyPrefix` | default `pariksha` |
