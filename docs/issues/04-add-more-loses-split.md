# fix: make "Add & Add More" show errors and keep the split

## What
Two problems with "Add & Add More" in the expense form:
1. With a required field missing, it does nothing and does not say why.
2. After saving, the next expense starts with nobody selected in the split.

Found by reading the code, not reproduced yet.

## Cause
1. `ExpenseForm.vue`, `onAddMore()` calls `validate()` and returns when there are errors. It does not go through the form's submit, so the errors never reach the fields.
2. `pages/expenses/add.vue`, `onAddMore()` replaces the form data with empty values but keeps the same group. The watchers that fill the split react to a new group or new members, and neither changes. `splitByUser()` then creates missing entries with `included: false`. The payer is filled in the same way, so check whether it is lost too.

## Scope
- Show the same field errors as the main button, and move focus to the first one.
- After a save, start with the same defaults as a freshly opened form for that group: everyone selected, current user as payer. Keep the group and the split mode, as today.

## Done when
- [ ] With a missing field, "Add & Add More" shows the same errors as "Add"
- [ ] The second expense has the same default split and payer as the first
- [ ] Works for normal and subgroup groups
- [ ] Covered in `ExpenseForm.test.ts`
