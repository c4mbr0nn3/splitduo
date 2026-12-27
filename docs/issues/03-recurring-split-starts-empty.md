# fix: select everyone by default in a new recurring expense

## What
In a new recurring expense nobody is selected in the split, and that stays so after typing the amount. The normal expense form selects everyone.

## Steps to reproduce
1. Open a group, then Recurring, and add a new one.
2. Type an amount: everyone is still unselected, and saving asks for at least one person.

Reproduced on `feat/ui-overhaul`; the logic is the same on `main`.

## Cause
In `RecurringExpenseForm.vue`, `updateUserSplits()` and `updateAliasSplits()` create entries with `included = amountMillis.value > 0`. Members load before an amount is typed, so every entry starts as not included. Later runs keep existing entries as they are.

`ExpenseForm.vue` uses `included: !isEditMode.value` instead.

## Scope
- For a new template, include every member (or subgroup) from the start.
- When editing, keep today's behaviour: someone who joined after the template was saved must not be added to the split silently.

## Done when
- [ ] A new recurring expense starts with everyone selected and splits equally once an amount is typed
- [ ] Editing a template never changes who is included by itself
- [ ] Works for normal and subgroup groups
- [ ] Covered in `RecurringExpenseForm.test.ts`
