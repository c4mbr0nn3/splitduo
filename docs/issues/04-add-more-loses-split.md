# fix: make "Add & Add More" show errors and keep the split

## What
Three problems with "Add & Add More" in the expense form:
1. With a required field missing, it does nothing and does not say why.
2. After saving, the next expense starts with nobody selected in the split and no payer.
3. Receipts picked for the first expense stay listed, although they are not attached to the next one.

2 and 3 are reproduced; 1 was found by reading the code. The button is easier to reach since the UI overhaul (it was in a menu before), so more people will run into this.

## Cause
1. `ExpenseForm.vue`, `onAddMore()` calls `validate()` and returns when there are errors. It does not go through the form's submit, so the errors never reach the fields.
2. `pages/expenses/add.vue`, `onAddMore()` replaces the form data with empty values but keeps the same group. The watchers that fill the split react to a new group or new members, and neither changes. `splitByUser()` then creates missing entries with `included: false`. The payer is filled in the same way, so it is lost too.
3. The list of selected files is kept inside `ExpenseForm.vue` and is not cleared when the page resets the form data.

## Scope
- Show the same field errors as the main button, and move focus to the first one.
- After a save, start with the same defaults as a freshly opened form for that group: everyone selected, current user as payer. Keep the group and the split mode, as today.
- Clear the list of selected receipts after they have been uploaded.

## Done when
- [ ] With a missing field, "Add & Add More" shows the same errors as "Add"
- [ ] The second expense has the same default split and payer as the first
- [ ] Receipts of the first expense are no longer listed on the second
- [ ] Works for normal and subgroup groups
- [ ] Covered in `ExpenseForm.test.ts`
