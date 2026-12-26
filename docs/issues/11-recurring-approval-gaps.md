# fix: subgroup names and reject confirmation when approving recurring expenses

## What
1. In a group with subgroups, the approve dialog calls every subgroup "Unknown member", so nobody can check the split before approving it.
2. Reject inside that dialog acts at once. Reject in the list asks for confirmation first.
3. The reason why a schedule was paused comes from the server, and some reasons are always in English.

Found by reading the code; 1 was also seen with simulated data.

## Cause
1. `ApproveRecurringDialog.vue` loads names once, when it is mounted, and only asks for subgroups if the selected expense uses them. The page mounts the dialog with a placeholder before anything is selected, so subgroups are never loaded.
2. `onReject()` in the dialog emits `rejected` directly.
3. `RecurringExpenseGenerationJob.cs` stores the reason as text on the template.

## Scope
- Load subgroups when the dialog opens for an expense that uses them, or pass them in from the page. Then show the share bar there too: it is hidden for subgroups because the names are missing.
- Ask for confirmation in both places.
- Store a reason code instead of text and translate it in the frontend. Keep showing old texts as they are.

## Done when
- [ ] The approve dialog names each subgroup and shows its share
- [ ] Rejecting asks for confirmation wherever it starts
- [ ] In Italian, new pause reasons are in Italian
