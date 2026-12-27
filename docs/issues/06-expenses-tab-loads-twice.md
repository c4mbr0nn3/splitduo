# perf: load the expenses tab only once

## What
Opening a group requests expenses, balance summary and stats twice. Found by reading the code; confirm it in the network panel first.

## Cause
`pages/groups/[id]/index.vue` hides its content while `isLoading` is true. That flag starts as false and becomes true when the group request starts, so `ExpensesTab` is mounted, removed and mounted again, and each mount loads everything.

## Scope
- Do not mount the tab until the first group load has finished.
- In the same component, `paidByFormerMembers` ("Left the group" in "Who paid") is calculated once on mount. Deleting an expense paid by a former member leaves it, and the group total, too high until the page is reopened. Refreshing it needs another stats request after a delete, which is acceptable once the double load is gone.

## Done when
- [ ] Opening a group sends each of the three requests once
- [ ] After deleting a former member's expense, "Who paid" and the group total are right without reopening the page
- [ ] Archiving, unarchiving and Retry still work
