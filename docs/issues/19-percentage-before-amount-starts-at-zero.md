# fix: start with equal percentages when no amount is typed yet

## What
Switching a new expense to percentages before typing the amount gives everyone 0%. Typing the amount afterwards does not change that, so saving stays disabled until the user presses "Split equally" or fixes the percentages by hand.

## Steps to reproduce
1. Open the form for a new expense and leave the amount empty.
2. Switch the split to percentages, then type an amount.
3. Everyone is still at 0% and saving is disabled.

Reproduced in a temporary component test with a normal group, not in the browser.

## Cause
In `ExpenseForm.vue`, `onModeChange()` calculates the percentages from the current amounts. Without an amount these are all 0, so the percentages are 0 too. Typing an amount never recalculates them, because in percentage mode the percentages are what the user chose.

## Scope
- When switching to percentages without an amount, give the selected people (or subgroups) equal percentages adding up to 100. `assignEqualPercentages()` already does this.
- With an amount, keep converting the current amounts.

## Done when
- [ ] Switching to percentages without an amount gives equal percentages adding up to 100
- [ ] Typing the amount afterwards keeps them, and the split does not block saving
- [ ] Custom amounts are still converted to matching percentages
- [ ] Works for normal and subgroup groups
- [ ] Covered in `ExpenseForm.test.ts`
