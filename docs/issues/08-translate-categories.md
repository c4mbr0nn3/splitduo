# fix: translate category and payment mode names

## What
Category and payment mode names are always English, so the Italian app shows "Housing" or "Other".

## Cause
The API returns the names of the `ExpenseCategory` and `PaymentMode` enums. The ids are fixed, so the frontend can translate them without an API change.

## Scope
- Translate by id in `useCategories` and `usePaymentModes`, with keys in `en.json` and `it.json`.
- Cover every place that shows them: expense rows, both forms, filters, settlements, import mapping, and the stats category chart, which uses `categoryName` from its own response.
- Fall back to the API name for an id without a translation.
- `ExpenseCard.vue` hides the payment mode when its name is "other". Compare the id instead, or this breaks once names are translated.

## Done when
- [ ] With the app in Italian, no category or payment mode name appears in English
- [ ] Switching language updates the names without a reload
- [ ] An unknown id shows the name from the API
