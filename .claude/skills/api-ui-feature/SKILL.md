---
name: api-ui-feature
description: Adds or changes a Pariksha feature that crosses the .NET API and the React UI, such as a new field on a screen, a new endpoint, a form, a list filter or an export. Use when a task changes a DTO, controller, service or validator together with CRMUI types, API functions, mocks or screens, or connects a screen to the real API.
---

# A feature across the API and the UI

If data is stored or queried differently, do the `database-change` skill first, then continue here.

Batches are a complete example. Read the matching file before writing a new one:
`AdminBatchesController.cs`, `BatchService.cs`, `PeopleDtos.cs`, `CrmMappers.cs`, `CrmValidators.cs`, and in the UI `adminPeople.api.ts`, `mocks/admin/people.ts`, `features/admin/queries.ts`, `features/admin/batches/`.

## API (`CRMApi/src`)

1. **DTO** in `Pariksha.Application/Dtos/`: the same shape as the type in `CRMUI/src/types/`, in camelCase JSON. Fill it in `Pariksha.Application/Mapping/`.
2. **Validator** in `Pariksha.Application/Validators/`: found automatically. Messages are plain sentences a user can act on.
3. **Service** in `Pariksha.Application/Services/`: take the tenant from `_currentUser.TenantId`, never from the request. Return a `Result`. Add new errors to `Common/Errors.cs`. Take the time from `IClock`.
4. **Register** a new service in `Pariksha.Application/DependencyInjection.cs`, and a new repository in `Pariksha.Infrastructure/DependencyInjection.cs`.
5. **Controller** in `Pariksha.Api/Controllers/`: only call the service and return `Respond`, `RespondCreated`, `RespondNoContent`, `RespondCsv` or `RespondFile`.
   - **Every action needs `[Authorize]`** on itself or its class, with a `Permissions` policy or a role. There is no fallback policy, so an action without it is public. Use `[AllowAnonymous]` only on purpose, and say why.
   - Staff writes are audited automatically. A `GET` that hands out personal data or the books is audited only if the action name starts with `Export`, `Reveal` or `Download`.
6. **Tests** in `tests/Pariksha.Application.Tests/`: the allowed case, the refused case and each new validation rule.

## UI (`CRMUI/src`)

1. **Type** in `types/`, matching the DTO.
2. **API function** in `api/`: keep the comment with method, route and answers. Write both branches: `if (!env.useMockApi) return http...`, then `simulate(...)`. Build query strings with `withQuery`.
3. **Mock** in `mocks/`: return the new data. The mock guard must refuse the same roles as the controller.
4. **Query hook** in the feature's `queries.ts`: use its key list, and refresh every affected key after a change.
5. **Form schema** in `schemas/`: messages are translation keys. Limits match the API validator. Show server errors beside their fields, as `applyServerErrors` does.
6. **Screen** in `features/`: use `QueryState`, so loading, error, empty and content all exist. Use the shared parts in `components/`.
7. **New page:** add it to `app/paths.ts`, `app/router.tsx` with its roles, and `app/nav.ts`.
8. **Text** in both `i18n/locales/en.json` and `hi.json`. Mark Hindi you are unsure of for the user to check.
9. **Accessibility:** touch targets of at least 44 px, a visible focus ring, keyboard use, and never colour alone.

## Often forgotten

- The same data in CSV exports, Excel reports, PDF receipts, Excel import templates or demo data. Ask if it is unclear.
- The endpoint page in `CRMApi/docs/` (modules 3 to 8).
- Who may see the field: a student's DTO must not gain staff-only data.

## Finish

1. From `CRMApi`: `dotnet build Pariksha.slnx`, then `dotnet test Pariksha.slnx`.
2. From `CRMUI`: `npm run typecheck`, then `npm run build`. There are no frontend tests, so say what you checked by hand.
3. If the database, a repository, tenant handling, authentication, a webhook, a cache or a job changed, ask `tenant-isolation-reviewer` to review it.
4. Report what was not run, including the SQL tests and the screen with real data.
