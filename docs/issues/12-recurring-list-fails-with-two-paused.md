# fix: load recurring expenses when several templates have been paused

## What
Once two recurring templates in the same group have been paused, the Recurring page stops working and shows "Unable to load group". Resuming them does not help.

## Why
Nobody in that group can see, approve or change recurring expenses in the app any more.

## Steps to reproduce
1. Create two recurring templates in one group.
2. Pause both.
3. Open the Recurring page: `GET /groups/{id}/recurring-expenses?includeInactive=true` answers 500 every time.

Reproduced on the current backend, also with two templates that were paused and then resumed.

## Cause
`RecurringExpensesService.cs`, in the method that lists templates, runs `MapTemplate` for all templates at once with `Task.WhenAll`. For a template with a pause in its history, `MapTemplate` queries the database. Entity Framework does not allow two queries at the same time on one `DbContext`, so the second one throws.

## Scope
- Load what `MapTemplate` needs for all templates in one query, or map the templates one after the other.
- Do not run queries on the same `DbContext` in parallel anywhere else in this service.

## Done when
- [ ] The list loads with several paused templates, and with several resumed ones
- [ ] Covered in `RecurringExpensesTests.cs` with at least two paused templates
