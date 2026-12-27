# fix: reset the split and payer when the group changes in a new expense

## What
When adding an expense without a preselected group, changing the group after filling in the form keeps parts of the old group's split and payer:

| Case | What the user gets |
|---|---|
| Amounts mode, normal groups | People in both groups keep their share and newcomers get 0. The current user is in both, so they can end up with the whole amount. The form accepts this and saves it |
| Percentage mode | Newcomers have no percentage, so the total is below 100% and saving is disabled |
| The chosen payer is not in the new group | The old payer stays selected. The form accepts it, then the backend rejects the expense |

## Steps to reproduce
1. Open `/expenses/add` without a preselected group and pick a normal group.
2. Type an amount of 90, then change to another normal group where you are the only shared member.
3. You owe 90 and everyone else 0.

Reproduced in a temporary component test, not in the browser. The backend check was read in the code (`PaidByUserNotMember` in `ExpensesService.cs`).

## Cause
In `ExpenseForm.vue`:
- `updateUserSplits()` and `updateAliasSplits()` keep existing entries by id and add newcomers with 0. That is right when the member list of the same group changes, but not when the group itself changes. In amounts mode the kept shares are then rescaled to the full amount.
- In percentage mode, equal percentages are only assigned when there were no entries at all.
- `applyDefaultPayer()` returns early when a payer is already set, without checking that they are a member.

## Scope
- When the user changes the group, start with that group's defaults: everyone selected, equal split, current user as payer. Keep the split mode and everything else typed.
- Reuse the defaults that `startNextExpense()` already applies.

Not doing: changes to the edit page, or to how the split reacts when members change within the same group.

## Done when
- [ ] After changing group, everyone in the new group is selected with an equal split, in both split modes
- [ ] After changing group, the payer is always a member of the new group
- [ ] Title, amount, date, category, payment method, note and receipts are kept
- [ ] Works between normal and subgroup groups, in both directions
- [ ] Opening an existing expense does not change its split or payer
- [ ] Covered in `ExpenseForm.test.ts`
