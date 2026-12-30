# Module 9: one platform

Visitors, checking tests, teacher applications and the SuperAdmin's screens. All routes are under `/api/v1`. Errors have the shape `{ code, message, details }`.

## Visitors who have not signed in

| Method and route | Body | Answer |
|---|---|---|
| `POST /guest/session` | `{ key? }` | `200` `{ key, accessToken, accessTokenExpiresAt, used, limit }`. An unknown key gives a new visitor. 60 a minute for each address |

A visitor may start previous-year papers only: five different ones (`fn_guest_paper_limit`). The next one is `403 GUEST_LIMIT_REACHED`, and any other kind of test is refused. A paper already started can be finished and its result read. The count belongs to the key in the browser, so clearing the browser's data starts again.

## From draft to live

| Method and route | Who | What |
|---|---|---|
| `GET /admin/tests/my-subjects` | Teacher, Admin | `{ all, subjects }` |
| `POST /admin/tests/{id}/submit` | a teacher of the subject, Admin | sends a finished draft for checking. `422` lists what is missing |
| `POST /admin/tests/{id}/approve` | Admin | `{ submittedAt }` of the version on the screen. `409 TEST_CHANGED` when it was sent again since |
| `POST /admin/tests/{id}/request-changes` | Admin | `{ note }`, which the teacher reads |
| `POST /admin/tests/{id}/publish` | a teacher of the subject, Admin | `{ opensAt?, closesAt? }`. Nothing sent: open now, and open until someone ends it. `409 TEST_NOT_APPROVED` before approval |
| `POST /admin/tests/{id}/close` | a teacher of the subject, Admin | ends a live test |

A teacher works only on tests whose every section takes one of their subjects: `403 TEST_NOT_YOUR_SUBJECT`, or `NO_SUBJECTS_YET` when none are chosen. When a teacher changes a test that was sent or approved, it is a draft again. A teacher cannot change a question inside such a test, or one that shares its passage (`QUESTION_IN_CHECKED_TEST`). The database itself refuses a live test that is not approved.

## Applying to teach

| Method and route | Who | Answer |
|---|---|---|
| `GET /me/teacher-application` | Student, Applicant | `{ status, qualification, subjects, note?, appliedAt, decidedAt }`. `status` is `none`, `pending`, `approved` or `rejected` |
| `POST /me/teacher-application` | Student | multipart: `qualification`, `subjects`, `experience`, `phone` and the file `document` |
| `GET /crm/teacher-applications?status=` | Admin, SuperAdmin | the list. It names the document and never holds it |
| `GET /crm/teacher-applications/{id}/document` | Admin, SuperAdmin | the file, as an attachment. Every opening is in the audit log |
| `POST /crm/teacher-applications/{id}/approve` | Admin, SuperAdmin | `{ subjectIds }`. `204`. `409 APPLICATION_DECIDED` |
| `POST /crm/teacher-applications/{id}/reject` | Admin, SuperAdmin | `{ note }`. `204` |

While an application waits, the role is `applicant`, which opens nothing else. The document is a PDF, JPG or PNG of at most 5 MB. What it is, is decided by its first bytes and not by its name. It is stored in the table `teacher_documents`, which the API can add to and read but not change.

## The SuperAdmin

| Method and route | Answer |
|---|---|
| `GET /platform/overview` | the numbers of the home screen |
| `GET /platform/items/{kind}?search=&deleted=&page=&pageSize=` | `kind` is `people`, `tests`, `series`, `questions`, `batches`, `leads` or `coupons` |
| `DELETE /platform/items/{kind}/{id}` | `204`. Nothing is erased. `409 ITEM_PROTECTED` for a super admin |
| `POST /platform/items/{kind}/{id}/restore` | `204`. `409 RESTORE_CONFLICT` when something in use has the same email, phone, name or code |

A deleted person who signs in again gets `403 ACCOUNT_REMOVED` until they are restored. Payments, receipts, attempts and the audit log are records and cannot be deleted. `GET /admin/audit` shows the audit log to an Admin and the SuperAdmin.
