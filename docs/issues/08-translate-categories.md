# fix: translate category and payment mode names

## What
Category and payment mode names are always English, so the Italian app shows "Housing" or "Other".

The titles of pop-up messages ("Success", "Error") are always English too, because they are fixed defaults in `useNotifications.ts`.

Two smaller cases on the admin pages: role names in Edit User are always English, and AI usage numbers and dates follow the browser language instead of the app language.

## Cause
The API returns the names of the `ExpenseCategory` and `PaymentMode` enums. The ids are fixed, so the frontend can translate them without an API change.

## Scope
- Translate by id in `useCategories` and `usePaymentModes`, with keys in `en.json` and `it.json`.
- Cover every place that shows them: expense rows, both forms, filters, settlements, import mapping, and the stats category chart, which uses `categoryName` from its own response.
- Translate the default titles in `composables/utils/useNotifications.ts`.
- Translate the labels from `utils/userRoles.ts`, and pass the app language to `toLocaleString` in `admin/ai/index.vue`.
- Fall back to the API name for an id without a translation.
- `ExpenseCard.vue` hides the payment mode when its name is "other". Compare the id instead, or this breaks once names are translated.

## Done when
- [ ] With the app in Italian, no category or payment mode name appears in English
- [ ] Pop-up titles are in Italian
- [ ] Role names, and AI usage numbers and dates, follow the app language
- [ ] Switching language updates the names without a reload
- [ ] An unknown id shows the name from the API
