# fix: allow saving a percentage split after changing the amount

## What
With a percentage split, changing the expense amount makes the form refuse to save, even though the percentages add up to 100%.

## Steps to reproduce
1. Add an expense, enter an amount and switch the split to percentages.
2. Change the amount.
3. Save: the form says the split must equal the amount.

It also happens without changing the amount: leave exact amounts that do not add up, switch to percentages and make them total 100%.

Both reproduced on `feat/ui-overhaul`; the logic is the same on `main`.

## Cause
In `ExpenseForm.vue`, `validate()` compares `remainingMillis` with zero in both modes. In percentage mode `updateSplits()` returns early, so each `splitAmount` still belongs to the old amount and the check fails. Those amounts are not used for saving: `buildExpensePayload()` calculates them from the percentages with `distributeByPercentages`.

## Scope
- In percentage mode, validate only that the percentages add up (`isPercentageBalanced`). Keep the amount check for exact amounts.
- The same applies to normal and subgroup splits.

## Done when
- [ ] A percentage split can be saved after the amount changes, when adding and when editing
- [ ] A percentage split can be saved after switching from exact amounts that did not add up
- [ ] The saved shares add up exactly to the new amount
- [ ] Percentages that do not add up to 100% are still refused
- [ ] Exact amounts that do not add up are still refused
- [ ] Covered in `ExpenseForm.test.ts`
